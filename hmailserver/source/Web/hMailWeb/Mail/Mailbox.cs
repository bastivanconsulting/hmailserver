// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Text.RegularExpressions;
using hMailServer.Web.Items;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;
using MimeKit.Text;
using MimeKit.Utils;

namespace hMailServer.Web.Mail;

public sealed record FolderInfo(string Path, string Name, string Role, int Depth, int Unread, int Total);

public sealed record Address(string Name, string Email);

public sealed record MessageRow(uint Uid, Address From, Address[] To, string Subject, DateTimeOffset Date, string Preview, bool Read, bool Flagged,
    bool Answered, bool Draft, bool HasAttachments, bool Important, bool Invitation, long Size);

public sealed record MessagePage(int Total, MessageRow[] Messages);

public sealed record AttachmentInfo(string Part, string Name, string Type, long Size);

public sealed record MessageDetails(uint Uid, Address From, Address[] To, Address[] Cc, Address[] Bcc, Address[] ReplyTo, string Subject, DateTimeOffset Date, bool IsHtml,
    string Text, AttachmentInfo[] Attachments, string MessageId, string InReplyTo, Invitation? Invitation, bool Flagged, bool HasRemoteImages);

/// <summary>What the webmail and ActiveSync do with the mailbox.</summary>
public static partial class Mailbox
{
    // Commas and semicolons which are not within quotation marks.
    [GeneratedRegex(@"[,;](?=(?:[^""]*""[^""]*"")*[^""]*$)", RegexOptions.None, 1000)]
    private static partial Regex AddressSeparator();

    private const MessageSummaryItems RowItems = MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags |
        MessageSummaryItems.BodyStructure | MessageSummaryItems.InternalDate | MessageSummaryItems.Size | MessageSummaryItems.PreviewText;

    private static readonly (string Role, SpecialFolder Special, string Name, string[] Names)[] Roles =
    [
        ("drafts", SpecialFolder.Drafts, "Drafts", ["drafts", "brouillons", "draft"]),
        ("sent", SpecialFolder.Sent, "Sent", ["sent", "sent items", "sent messages", "envoyés", "éléments envoyés"]),
        ("archive", SpecialFolder.Archive, "Archive", ["archive", "archives"]),
        ("junk", SpecialFolder.Junk, "Junk", ["junk", "spam", "junk e-mail", "junk email", "courrier indésirable", "indésirables"]),
        ("trash", SpecialFolder.Trash, "Trash", ["trash", "deleted items", "deleted messages", "corbeille", "éléments supprimés"])
    ];

    public static async Task<List<IMailFolder>> GetFoldersAsync(ImapClient client, CancellationToken cancel)
    {
        var folders = new List<IMailFolder> { client.Inbox! };

        foreach (FolderNamespace item in client.PersonalNamespaces.Concat(client.SharedNamespaces))
        {
            foreach (IMailFolder folder in await client.GetFoldersAsync(item, StatusItems.None, false, cancel))
            {
                if (folder.FullName.Length > 0 && !folder.Attributes.HasFlag(FolderAttributes.NonExistent) && folders.TrueForAll(other => other.FullName != folder.FullName))
                    folders.Add(folder);
            }
        }

        return folders;
    }

    /// <summary>The purpose of a folder: what the server says, or else what the name means.</summary>
    public static string GetRole(IMailFolder folder)
    {
        if (folder.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase))
            return "inbox";

        foreach ((string role, SpecialFolder special, _, _) in Roles)
        {
            if (folder.Attributes.HasFlag(Enum.Parse<FolderAttributes>(special.ToString())))
                return role;
        }

        // Folders within others are the user's own, such as Customers/Archive.
        if (folder.ParentFolder is { FullName.Length: > 0 } parent && !parent.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase))
            return "";

        return Array.Find(Roles, item => item.Names.Contains(folder.Name.ToLowerInvariant())).Role ?? "";
    }

    public static async Task<FolderInfo[]> ListFoldersAsync(ImapClient client, CancellationToken cancel)
    {
        var result = new List<FolderInfo>();
        List<IMailFolder> folders = await GetFoldersAsync(client, cancel);

        // A new account only has an inbox.
        string[] roles = [.. folders.Select(GetRole)];
        foreach ((string role, _, string name, _) in Roles)
        {
            if (!roles.Contains(role))
                folders.Add(await CreateFolderAsync(client, null, name, cancel));
        }

        foreach (IMailFolder folder in folders)
        {
            // Calendar and contacts have their own pages.
            if (ItemStore.IsItemFolder(folder))
                continue;

            bool selectable = !folder.Attributes.HasFlag(FolderAttributes.NoSelect);
            if (selectable)
                await folder.StatusAsync(StatusItems.Unread | StatusItems.Count, cancel);

            int depth = folder.FullName.Count(character => character == folder.DirectorySeparator);
            result.Add(new FolderInfo(folder.FullName, folder.Name, GetRole(folder), depth, selectable ? folder.Unread : 0, selectable ? folder.Count : 0));
        }

        return [.. result];
    }

    public static async Task<IMailFolder> GetFolderAsync(ImapClient client, string path, CancellationToken cancel)
    {
        try
        {
            return path.Equals("INBOX", StringComparison.OrdinalIgnoreCase) ? client.Inbox! : await client.GetFolderAsync(path, cancel);
        }
        catch (FolderNotFoundException)
        {
            throw new UserException(HttpStatusCode.NotFound, "folderNotFound");
        }
    }

    /// <summary>Returns the folder with the role, which is created the first time it's needed.</summary>
    public static async Task<IMailFolder> GetRoleFolderAsync(ImapClient client, string role, CancellationToken cancel)
    {
        if (role == "inbox")
            return client.Inbox!;

        foreach (IMailFolder folder in await GetFoldersAsync(client, cancel))
        {
            if (GetRole(folder) == role)
                return folder;
        }

        string? name = Array.Find(Roles, item => item.Role == role).Name;
        if (name == null)
            throw new UserException(HttpStatusCode.BadRequest, "folderNotFound");

        return await CreateFolderAsync(client, null, name, cancel);
    }

    public static async Task<IMailFolder> CreateFolderAsync(ImapClient client, string? parent, string name, CancellationToken cancel)
    {
        name = name.Trim();
        IMailFolder parentFolder = string.IsNullOrEmpty(parent) ? client.GetFolder(client.PersonalNamespaces[0]) : await GetFolderAsync(client, parent, cancel);

        if (name.Length is 0 or > 100 || name.Contains(parentFolder.DirectorySeparator) || name.Any(char.IsControl))
            throw new UserException(HttpStatusCode.BadRequest, "badFolderName");

        IMailFolder folder = await parentFolder.CreateAsync(name, true, cancel)
            ?? throw new UserException(HttpStatusCode.BadRequest, "badFolderName");
        await folder.SubscribeAsync(cancel);
        return folder;
    }

    public static async Task<MessagePage> ListMessagesAsync(ImapClient client, string path, int skip, int take, string? filter, string? text, CancellationToken cancel)
    {
        IMailFolder folder = await GetFolderAsync(client, path, cancel);
        await folder.OpenAsync(FolderAccess.ReadOnly, cancel);

        take = Math.Clamp(take, 1, 100);
        skip = Math.Max(0, skip);

        SearchQuery? query = filter switch
        {
            "unread" => SearchQuery.NotSeen,
            "flagged" => SearchQuery.Flagged,
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(text))
        {
            SearchQuery contains = SearchQuery.SubjectContains(text).Or(SearchQuery.FromContains(text)).Or(SearchQuery.ToContains(text)).Or(SearchQuery.BodyContains(text));
            query = query == null ? contains : query.And(contains);
        }

        IList<IMessageSummary> summaries;
        int total;

        if (query == null)
        {
            // The messages are in the order they arrived, so the newest are last.
            total = folder.Count;
            int last = total - 1 - skip;
            if (last < 0)
                return new MessagePage(total, []);

            summaries = await folder.FetchAsync(Math.Max(0, last - take + 1), last, RowItems, cancel);
        }
        else
        {
            IList<UniqueId> found = await folder.SearchAsync(query, cancel);
            total = found.Count;

            UniqueId[] page = [.. found.OrderByDescending(uid => uid.Id).Skip(skip).Take(take)];
            summaries = page.Length == 0 ? [] : await folder.FetchAsync(page, RowItems, cancel);
        }

        return new MessagePage(total, [.. summaries.OrderByDescending(summary => summary.UniqueId.Id).Select(CreateRow)]);
    }

    private static MessageRow CreateRow(IMessageSummary summary)
    {
        MessageFlags flags = summary.Flags ?? MessageFlags.None;

        return new MessageRow(summary.UniqueId.Id, GetAddresses(summary.Envelope?.From).FirstOrDefault() ?? new Address("", ""), GetAddresses(summary.Envelope?.To),
            summary.Envelope?.Subject ?? "", summary.InternalDate ?? summary.Envelope?.Date ?? default, summary.PreviewText ?? "",
            flags.HasFlag(MessageFlags.Seen), flags.HasFlag(MessageFlags.Flagged), flags.HasFlag(MessageFlags.Answered), flags.HasFlag(MessageFlags.Draft),
            GetAttachments(summary).Count > 0, false, GetCalendarPart(summary) != null, summary.Size ?? 0);
    }

    public static Address[] GetAddresses(InternetAddressList? list) =>
        list == null ? [] : [.. list.Mailboxes.Select(mailbox => new Address(mailbox.Name ?? "", mailbox.Address))];

    private static List<BodyPartBasic> GetAttachments(IMessageSummary summary) =>
        [.. summary.BodyParts.Where(part => part is not BodyPartText { IsAttachment: false } && !part.ContentType.IsMimeType("text", "calendar") &&
            // Pictures within the text are shown there.
            (part.IsAttachment || (part.ContentId == null && !part.ContentType.IsMimeType("multipart", "*"))))];

    private static BodyPartBasic? GetCalendarPart(IMessageSummary summary) =>
        summary.BodyParts.FirstOrDefault(part => part.ContentType.IsMimeType("text", "calendar"));

    public static async Task<IMessageSummary> GetSummaryAsync(IMailFolder folder, uint uid, CancellationToken cancel)
    {
        IList<IMessageSummary> found = await folder.FetchAsync([new UniqueId(uid)], RowItems & ~MessageSummaryItems.PreviewText, cancel);
        return found.FirstOrDefault() ?? throw new UserException(HttpStatusCode.NotFound, "messageNotFound");
    }

    public static async Task<MessageDetails> ReadMessageAsync(MailSession session, ImapClient client, string path, uint uid, CancellationToken cancel)
    {
        IMailFolder folder = await GetFolderAsync(client, path, cancel);
        await folder.OpenAsync(FolderAccess.ReadWrite, cancel);

        IMessageSummary summary = await GetSummaryAsync(folder, uid, cancel);
        string html = await GetTextAsync(folder, summary, summary.HtmlBody, cancel);
        string text = html.Length > 0 ? "" : await GetTextAsync(folder, summary, summary.TextBody, cancel);

        Invitation? invitation = null;
        if (GetCalendarPart(summary) is BodyPartText calendar)
            invitation = CalendarItem.ReadInvitation(await GetTextAsync(folder, summary, calendar, cancel), session.User);

        if (summary.Flags?.HasFlag(MessageFlags.Seen) != true)
            await folder.AddFlagsAsync(summary.UniqueId, MessageFlags.Seen, true, cancel);

        Envelope envelope = summary.Envelope ?? new Envelope();

        return new MessageDetails(uid, GetAddresses(envelope.From).FirstOrDefault() ?? new Address("", ""), GetAddresses(envelope.To), GetAddresses(envelope.Cc), GetAddresses(envelope.Bcc),
            GetAddresses(envelope.ReplyTo), envelope.Subject ?? "", summary.InternalDate ?? envelope.Date ?? default, html.Length > 0, text,
            ListAttachments(summary),
            envelope.MessageId ?? "", envelope.InReplyTo ?? "", invitation, summary.Flags?.HasFlag(MessageFlags.Flagged) == true, html.Length > 0 && MessageHtml.HasRemoteImages(html));
    }

    public static AttachmentInfo[] ListAttachments(IMessageSummary summary) =>
        [.. GetAttachments(summary).Select(part => new AttachmentInfo(part.PartSpecifier, part.FileName ?? GetDefaultName(part), part.ContentType.MimeType,
            // As a file, and not as it's encoded within the message.
            part.ContentTransferEncoding?.Equals("base64", StringComparison.OrdinalIgnoreCase) == true ? part.Octets * 57L / 78 : part.Octets))];

    private static string GetDefaultName(BodyPartBasic part) => part.ContentType.IsMimeType("message", "rfc822") ? "message.eml" : "attachment";

    public static async Task<string> GetTextAsync(IMailFolder folder, IMessageSummary summary, BodyPartText? part, CancellationToken cancel)
    {
        if (part == null)
            return "";

        return await folder.GetBodyPartAsync(summary.UniqueId, part, cancel) is TextPart text ? text.Text ?? "" : "";
    }

    public static async Task MoveAsync(ImapClient client, string path, uint[] uids, string target, CancellationToken cancel)
    {
        // A role such as @trash, or the path of a folder.
        IMailFolder destination = target.StartsWith('@') ? await GetRoleFolderAsync(client, target[1..], cancel) : await GetFolderAsync(client, target, cancel);
        IMailFolder folder = await GetFolderAsync(client, path, cancel);
        UniqueId[] ids = [.. uids.Select(uid => new UniqueId(uid))];

        if (ids.Length == 0)
            return;

        await folder.OpenAsync(FolderAccess.ReadWrite, cancel);

        // What's deleted in the trash is gone.
        if (folder.FullName == destination.FullName)
        {
            if (GetRole(folder) == "trash")
                await RemoveAsync(folder, ids, cancel);
            return;
        }

        await folder.MoveToAsync(ids, destination, cancel);
    }

    public static async Task RemoveAsync(IMailFolder folder, IList<UniqueId> ids, CancellationToken cancel)
    {
        await folder.AddFlagsAsync(ids, MessageFlags.Deleted, true, cancel);
        await folder.ExpungeAsync(ids, cancel);
    }

    /// <summary>
    /// Sends the message and keeps a copy in the folder for sent messages. Returns false if it was
    /// sent, but the copy could not be saved, for example because the mailbox is full.
    /// </summary>
    public static async Task<bool> SendAsync(MailSession session, MimeMessage message, CancellationToken cancel)
    {
        await session.SendAsync(message, cancel);

        // The message is on its way, so this must not look like a failure, or be interrupted.
        try
        {
            await session.UseAsync(async client =>
            {
                IMailFolder sent = await GetRoleFolderAsync(client, "sent", CancellationToken.None);
                await sent.AppendAsync(message, MessageFlags.Seen, CancellationToken.None);
            }, CancellationToken.None);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>Creates a message from what the user has written, with a version in plain text.</summary>
    public static MimeMessage CreateMessage(MailSession session, string? name, string to, string cc, string bcc, string subject, string html,
        string? inReplyTo, IEnumerable<MimeEntity> attachments, bool isDraft)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(name ?? "", session.User));
        AddAddresses(message.To, to, isDraft);
        AddAddresses(message.Cc, cc, isDraft);
        AddAddresses(message.Bcc, bcc, isDraft);
        message.Subject = subject.ReplaceLineEndings(" ");
        message.MessageId = MimeUtils.GenerateMessageId(session.Domain);

        if (!string.IsNullOrEmpty(inReplyTo) && MimeUtils.EnumerateReferences(inReplyTo).FirstOrDefault() is string reference)
        {
            message.InReplyTo = reference;
            message.References.Add(reference);
        }

        string clean = MessageHtml.CleanOutgoing(html);
        var builder = new BodyBuilder { HtmlBody = clean, TextBody = MessageHtml.ToText(clean) };
        foreach (MimeEntity attachment in attachments)
            builder.Attachments.Add(attachment);

        message.Body = builder.ToMessageBody();
        return message;
    }

    private static void AddAddresses(InternetAddressList list, string text, bool isDraft)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (!InternetAddressList.TryParse(text.Replace(';', ','), out InternetAddressList? parsed) || !parsed.Mailboxes.All(mailbox => mailbox.Address.Contains('@')))
        {
            if (!isDraft)
                throw new UserException(HttpStatusCode.BadRequest, "badAddress");

            // The user may still be writing the last address, so the others are kept.
            foreach (string part in AddressSeparator().Split(text))
            {
                if (MailboxAddress.TryParse(part, out MailboxAddress? mailbox) && mailbox.Address.Contains('@'))
                    list.Add(mailbox);
            }
            return;
        }

        list.AddRange(parsed);
    }
}
