// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Security.Cryptography;
using System.Text;
using hMailServer.Web.Mail;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;

namespace hMailServer.Web.Items;

/// <summary>The version changes every time the item is saved.</summary>
public sealed record StoredItem(string Id, uint Version, string Content);

/// <summary>
/// Events and contacts are messages in folders of their own. They are therefore included in the
/// backups and the quota, and copied within a cluster, with every database hMail V2 supports.
/// </summary>
public sealed class ItemStore
{
    public static readonly ItemStore Calendar = new("hMail Calendar", "calendar");
    public static readonly ItemStore Contacts = new("hMail Contacts", "vcard");

    private const string IdHeader = "X-hMail-Item";

    private readonly string _folderName;
    private readonly string _subtype;

    private ItemStore(string folderName, string subtype)
    {
        _folderName = folderName;
        _subtype = subtype;
    }

    public string FolderName => _folderName;

    public static bool IsItemFolder(IMailFolder folder) => folder.FullName == Calendar._folderName || folder.FullName == Contacts._folderName;

    /// <summary>Identifiers of others can be long and contain anything.</summary>
    public static string CreateId(string uid) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(uid)), 0, 16);

    private sealed class Cache
    {
        public uint Validity;
        public readonly Dictionary<uint, StoredItem?> Items = [];
    }

    private async Task<IMailFolder> OpenAsync(ImapClient client, FolderAccess access, CancellationToken cancel)
    {
        IMailFolder folder;
        try
        {
            folder = await client.GetFolderAsync(_folderName, cancel);
        }
        catch (FolderNotFoundException)
        {
            folder = await Mailbox.CreateFolderAsync(client, null, _folderName, cancel);
        }

        await folder.OpenAsync(access, cancel);
        return folder;
    }

    public async Task<List<StoredItem>> LoadAsync(MailSession session, ImapClient client, CancellationToken cancel)
    {
        IMailFolder folder = await OpenAsync(client, FolderAccess.ReadOnly, cancel);
        return await LoadAsync(session, folder, cancel);
    }

    private async Task<List<StoredItem>> LoadAsync(MailSession session, IMailFolder folder, CancellationToken cancel)
    {
        Cache cache = session.GetCache(_folderName, () => new Cache());

        if (cache.Validity != folder.UidValidity)
        {
            cache.Items.Clear();
            cache.Validity = folder.UidValidity;
        }

        HashSet<uint> uids = folder.Count == 0 ? [] : [.. (await folder.FetchAsync(0, -1, MessageSummaryItems.UniqueId, cancel)).Select(summary => summary.UniqueId.Id)];

        foreach (uint removed in cache.Items.Keys.Where(uid => !uids.Contains(uid)).ToArray())
            cache.Items.Remove(removed);

        foreach (uint uid in uids.Where(uid => !cache.Items.ContainsKey(uid)))
            cache.Items[uid] = Read(uid, await folder.GetMessageAsync(new UniqueId(uid), cancel));

        // If an old version could not be removed when an item was saved, the latest one counts.
        return [.. cache.Items.Values.OfType<StoredItem>().GroupBy(item => item.Id).Select(group => group.MaxBy(item => item.Version)!)];
    }

    private StoredItem? Read(uint uid, MimeMessage message)
    {
        string? id = message.Headers[IdHeader];
        TextPart? part = message.BodyParts.OfType<TextPart>().FirstOrDefault(text => text.ContentType.IsMimeType("text", _subtype));
        return id == null || part?.Text == null ? null : new StoredItem(id.Trim(), uid, part.Text);
    }

    public async Task<StoredItem?> FindAsync(MailSession session, ImapClient client, string id, CancellationToken cancel) =>
        (await LoadAsync(session, client, cancel)).Find(item => item.Id == id);

    public async Task<StoredItem> SaveAsync(MailSession session, ImapClient client, string id, string title, string content, CancellationToken cancel)
    {
        IMailFolder folder = await OpenAsync(client, FolderAccess.ReadWrite, cancel);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("", session.User));
        message.To.Add(new MailboxAddress("", session.User));
        message.Subject = title.ReplaceLineEndings(" ");
        message.Headers.Add(IdHeader, id);
        message.Body = new TextPart(_subtype) { Text = content };

        // The new version is saved before the old one is removed, so that nothing can be lost.
        await folder.AppendAsync(message, MessageFlags.Seen, cancel);
        List<StoredItem> items = await LoadAsync(session, folder, cancel);
        StoredItem saved = items.Find(item => item.Id == id) ?? throw new InvalidDataException("The item was not saved.");

        Cache cache = session.GetCache(_folderName, () => new Cache());
        await RemoveAsync(folder, cache, item => item.Id == id && item.Version != saved.Version, cancel);

        return saved;
    }

    public async Task DeleteAsync(MailSession session, ImapClient client, string id, CancellationToken cancel)
    {
        IMailFolder folder = await OpenAsync(client, FolderAccess.ReadWrite, cancel);
        await LoadAsync(session, folder, cancel);
        await RemoveAsync(folder, session.GetCache(_folderName, () => new Cache()), item => item.Id == id, cancel);
    }

    private static async Task RemoveAsync(IMailFolder folder, Cache cache, Predicate<StoredItem> condition, CancellationToken cancel)
    {
        UniqueId[] uids = [.. cache.Items.Where(pair => pair.Value != null && condition(pair.Value)).Select(pair => new UniqueId(pair.Key))];
        if (uids.Length == 0)
            return;

        await Mailbox.RemoveAsync(folder, uids, cancel);
        foreach (UniqueId uid in uids)
            cache.Items.Remove(uid.Id);
    }
}
