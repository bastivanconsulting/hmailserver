// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Globalization;
using System.Text;
using System.Xml.Linq;
using hMailServer.Web.Items;
using hMailServer.Web.Mail;
using MailKit;
using MailKit.Search;
using MimeKit;

namespace hMailServer.Web.ActiveSync;

/// <summary>What a device wants to have of the text of a message. Types: 1 = text, 2 = HTML, 4 = the whole message.</summary>
public sealed record BodyOptions(int[] Types, Dictionary<int, int> Limits, int MimeSupport)
{
    private static readonly XNamespace Air = "AirSync", Base = "AirSyncBase";

    public static BodyOptions Read(XElement? options)
    {
        XElement[] preferences = [.. options?.Elements(Base + "BodyPreference") ?? []];
        var limits = new Dictionary<int, int>();

        foreach (XElement preference in preferences)
        {
            if (int.TryParse(preference.Element(Base + "Type")?.Value, out int type) && int.TryParse(preference.Element(Base + "TruncationSize")?.Value, out int size) && size >= 0)
                limits[type] = size;
        }

        int[] types = [.. preferences.Select(item => int.TryParse(item.Element(Base + "Type")?.Value, out int type) ? type : 0).Where(type => type is 1 or 2 or 4)];
        return new BodyOptions(types.Length > 0 ? types : [1], limits, int.TryParse(options?.Element(Air + "MIMESupport")?.Value, out int support) ? support : 0);
    }

    public int? GetLimit(int type) => Limits.TryGetValue(type, out int limit) ? limit : null;
}

public sealed partial class CommandHandler
{
    private const int MaxWindow = 100;

    private async Task<XElement?> SyncAsync(XElement? request, CancellationToken cancel)
    {
        // Without content, the device wants the same as the last time, which is not remembered.
        if (request?.Element(Air + "Collections") is not { } collections)
            return new XElement(Air + "Sync", new XElement(Air + "Status", 13));

        int wait = int.TryParse(request.Element(Air + "HeartbeatInterval")?.Value, out int seconds) ? seconds
            : int.TryParse(request.Element(Air + "Wait")?.Value, out int minutes) ? minutes * 60 : 0;
        if (wait != 0 && wait is < MinHeartbeat or > MaxHeartbeat)
            return new XElement(Air + "Sync", new XElement(Air + "Status", 14), new XElement(Air + "Limit", request.Element(Air + "Wait") != null ? MaxHeartbeat / 60 : MaxHeartbeat));

        DateTime end = DateTime.UtcNow.AddSeconds(wait);

        for (bool first = true; ; first = false)
        {
            var answers = new List<XElement>();

            if (first || await HasChangesAsync([.. collections.Elements(Air + "Collection").Select(item => item.Element(Air + "CollectionId")?.Value ?? "")], cancel) is { Count: > 0 })
            {
                await state.Lock.WaitAsync(cancel);
                try
                {
                    foreach (XElement collection in collections.Elements(Air + "Collection"))
                    {
                        if (await SyncCollectionAsync(collection, cancel) is { } answer)
                            answers.Add(answer);
                    }

                    if (answers.Count > 0)
                        store.Save(state);
                }
                finally
                {
                    state.Lock.Release();
                }
            }

            if (answers.Count > 0)
                return new XElement(Air + "Sync", new XElement(Air + "Collections", answers));

            // An empty answer means that nothing has changed.
            if (DateTime.UtcNow + PingInterval >= end)
                return null;

            await Task.Delay(PingInterval, cancel);
        }
    }

    private async Task<XElement?> SyncCollectionAsync(XElement request, CancellationToken cancel)
    {
        string id = request.Element(Air + "CollectionId")?.Value ?? "";
        string key = request.Element(Air + "SyncKey")?.Value ?? "0";

        XElement Fail(int status) => new(Air + "Collection", new XElement(Air + "SyncKey", "0"), new XElement(Air + "CollectionId", id), new XElement(Air + "Status", status));

        // 12 makes the device read the folders again.
        if (!state.Folders.TryGetValue(id, out FolderState? folder))
            return Fail(12);

        if (key == "0")
        {
            state.Collections[id] = new CollectionState { Key = 1 };
            return new XElement(Air + "Collection", new XElement(Air + "SyncKey", 1), new XElement(Air + "CollectionId", id), new XElement(Air + "Status", 1));
        }

        if (!state.Collections.TryGetValue(id, out CollectionState? known))
            return Fail(3);

        bool repeated = false;
        if (key != known.Key.ToString(CultureInfo.InvariantCulture))
        {
            // The last answer did not reach the device, so it asks once more.
            if (key != (known.Key - 1).ToString(CultureInfo.InvariantCulture) || known.PreviousItems == null)
                return Fail(3);

            known.Items = known.PreviousItems;
            known.Key--;
            repeated = true;
        }

        var items = new Dictionary<string, string>(known.Items);
        Dictionary<string, string> added = repeated ? new(known.Added) : [];
        BodyOptions options = BodyOptions.Read(request.Element(Air + "Options"));
        if (int.TryParse(request.Element(Air + "Options")?.Element(Air + "FilterType")?.Value, out int filter))
            known.Filter = filter;

        int window = int.TryParse(request.Element(Air + "WindowSize")?.Value, out int size) && size > 0 ? Math.Min(size, MaxWindow) : MaxWindow;
        bool wantsChanges = request.Element(Air + "GetChanges")?.Value != "0";
        bool trash = request.Element(Air + "DeletesAsMoves")?.Value != "0";

        var responses = new List<XElement>();
        XElement[] commands = [.. request.Element(Air + "Commands")?.Elements() ?? []];

        ISource source = folder.Type switch
        {
            CalendarType => new EventSource(this),
            ContactsType => new ContactSource(this),
            _ => new MessageSource(this, id, folder.Path, known, options, trash)
        };

        foreach (XElement command in commands)
        {
            if (await source.ApplyAsync(command, items, added, cancel) is { } response)
                responses.Add(response);
        }

        var changes = new List<XElement>();
        bool more = false;

        if (wantsChanges)
        {
            // Taken first: what arrives in the meantime is then reported once too often, and not never.
            string snapshot = await GetSnapshotAsync(folder, cancel) ?? "";

            if (commands.Length > 0 || snapshot.Length == 0 || snapshot != known.Snapshot || repeated)
            {
                Dictionary<string, string>? current = await source.ListAsync(cancel);
                if (current == null)
                    return Fail(3);

                foreach (string removed in items.Keys.Where(item => !current.ContainsKey(item)).ToArray())
                {
                    if (changes.Count >= window)
                    {
                        more = true;
                        break;
                    }
                    changes.Add(new XElement(Air + "Delete", new XElement(Air + "ServerId", removed)));
                    items.Remove(removed);
                }

                foreach ((string item, string version) in source.Sort(current))
                {
                    if (items.TryGetValue(item, out string? old) && old == version)
                        continue;

                    if (changes.Count >= window)
                    {
                        more = true;
                        break;
                    }

                    XElement[]? content = await source.ReadAsync(item, old != null, cancel);
                    if (content != null)
                        changes.Add(new XElement(Air + (old == null ? "Add" : "Change"), new XElement(Air + "ServerId", item), new XElement(Air + "ApplicationData", content)));
                    items[item] = version;
                }

                known.Snapshot = more ? "" : snapshot;
            }
        }

        if (changes.Count == 0 && commands.Length == 0 && !repeated)
            return null;

        known.PreviousItems = known.Items;
        known.Items = items;
        known.Added = added;
        known.Key++;

        return new XElement(Air + "Collection",
            new XElement(Air + "SyncKey", known.Key),
            new XElement(Air + "CollectionId", id),
            new XElement(Air + "Status", 1),
            responses.Count > 0 ? new XElement(Air + "Responses", responses) : null,
            more ? new XElement(Air + "MoreAvailable") : null,
            changes.Count > 0 ? new XElement(Air + "Commands", changes) : null);
    }

    private async Task<XElement> EstimateAsync(XElement request, CancellationToken cancel)
    {
        var answer = new XElement(Estimate + "GetItemEstimate");

        foreach (XElement collection in request.Descendants(Estimate + "Collection"))
        {
            string id = collection.Element(Estimate + "CollectionId")?.Value ?? "";
            int status = 1, count = 0;

            if (!state.Folders.TryGetValue(id, out FolderState? folder))
                status = 2;
            else if (!state.Collections.TryGetValue(id, out CollectionState? known) || collection.Element(Air + "SyncKey")?.Value != known.Key.ToString(CultureInfo.InvariantCulture))
                status = 4;
            else
            {
                ISource source = folder.Type switch
                {
                    CalendarType => new EventSource(this),
                    ContactsType => new ContactSource(this),
                    _ => new MessageSource(this, id, folder.Path, known, BodyOptions.Read(null), true)
                };

                Dictionary<string, string> current = await source.ListAsync(cancel) ?? [];
                count = known.Items.Keys.Count(item => !current.ContainsKey(item)) + current.Count(pair => !known.Items.TryGetValue(pair.Key, out string? old) || old != pair.Value);
            }

            answer.Add(new XElement(Estimate + "Response", new XElement(Estimate + "Status", status), new XElement(Estimate + "Collection",
                new XElement(Estimate + "CollectionId", id), status == 1 ? new XElement(Estimate + "Estimate", count) : null)));
        }

        return answer;
    }

    private Task<string?> GetSnapshotAsync(FolderState folder, CancellationToken cancel) => session.UseAsync(async client =>
    {
        string path = folder.Type switch { CalendarType => ItemStore.Calendar.FolderName, ContactsType => ItemStore.Contacts.FolderName, _ => folder.Path };
        try
        {
            IMailFolder source = await Mailbox.GetFolderAsync(client, path, cancel);
            await source.StatusAsync(StatusItems.Count | StatusItems.Unread | StatusItems.UidNext | StatusItems.UidValidity, cancel);
            return $"{source.UidValidity}-{source.UidNext?.Id}-{source.Count}-{source.Unread}";
        }
        catch (UserException)
        {
            return null;
        }
    }, cancel);

    private async Task<List<string>> HasChangesAsync(string[] folders, CancellationToken cancel)
    {
        var changed = new List<string>();
        foreach (string id in folders)
        {
            if (state.Folders.TryGetValue(id, out FolderState? folder) && state.Collections.TryGetValue(id, out CollectionState? known) &&
                await GetSnapshotAsync(folder, cancel) is string snapshot && snapshot != known.Snapshot)
                changed.Add(id);
        }
        return changed;
    }

    private async Task<XElement> PingAsync(XElement? request, CancellationToken cancel)
    {
        XElement Answer(int status, params object?[] content) => new(PingSpace + "Ping", new XElement(PingSpace + "Status", status), content);

        // What's left out is the same as the last time.
        if (int.TryParse(request?.Element(PingSpace + "HeartbeatInterval")?.Value, out int heartbeat))
            state.Heartbeat = heartbeat;
        if (request?.Element(PingSpace + "Folders") is { } folders)
            state.PingFolders = [.. folders.Elements(PingSpace + "Folder").Select(folder => folder.Element(PingSpace + "Id")?.Value ?? "")];

        if (state.Heartbeat == 0 || state.PingFolders.Length == 0)
            return Answer(3);
        if (state.Heartbeat is < MinHeartbeat or > MaxHeartbeat)
            return Answer(5, new XElement(PingSpace + "HeartbeatInterval", Math.Clamp(state.Heartbeat, MinHeartbeat, MaxHeartbeat)));
        if (state.PingFolders.Length > MaxPingFolders)
            return Answer(6, new XElement(PingSpace + "MaxFolders", MaxPingFolders));
        if (state.PingFolders.Any(id => !state.Folders.ContainsKey(id)))
            return Answer(7);

        string[] watched = state.PingFolders;
        DateTime end = DateTime.UtcNow.AddSeconds(state.Heartbeat);

        while (true)
        {
            List<string> changed = await HasChangesAsync(watched, cancel);
            if (changed.Count > 0)
                return Answer(2, new XElement(PingSpace + "Folders", changed.Select(id => new XElement(PingSpace + "Folder", id))));

            if (DateTime.UtcNow + PingInterval >= end)
                return Answer(1);

            await Task.Delay(PingInterval, cancel);
        }
    }

    private static string FormatTime(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static async Task<XElement[]> DescribeMessageAsync(IMailFolder folder, string folderId, IMessageSummary summary, BodyOptions options, CancellationToken cancel)
    {
        Envelope envelope = summary.Envelope ?? new Envelope();
        string subject = envelope.Subject ?? "";
        BodyPartText? calendar = summary.BodyParts.OfType<BodyPartText>().FirstOrDefault(part => part.ContentType.IsMimeType("text", "calendar"));
        Invitation? invitation = calendar == null ? null : CalendarItem.ReadInvitation(await Mailbox.GetTextAsync(folder, summary, calendar, cancel), "");

        var elements = new List<XElement?>
        {
            Optional(Mail + "To", envelope.To?.ToString() ?? ""),
            Optional(Mail + "Cc", envelope.Cc?.ToString() ?? ""),
            new(Mail + "From", envelope.From?.ToString() ?? ""),
            Optional(Mail + "ReplyTo", envelope.ReplyTo?.ToString() ?? ""),
            new(Mail + "Subject", subject),
            new(Mail + "DateReceived", FormatTime(summary.InternalDate ?? envelope.Date ?? DateTimeOffset.UnixEpoch)),
            Optional(Mail + "DisplayTo", string.Join(";", envelope.To?.Mailboxes.Select(mailbox => string.IsNullOrEmpty(mailbox.Name) ? mailbox.Address : mailbox.Name) ?? [])),
            Optional(Mail + "ThreadTopic", subject),
            new(Mail + "Importance", 1),
            new(Mail + "Read", summary.Flags?.HasFlag(MessageFlags.Seen) == true ? 1 : 0)
        };

        AddAttachments(elements, folderId, summary);
        elements.Add(await CreateBodyAsync(folder, summary, options, cancel));

        elements.Add(new XElement(Mail + "MessageClass", invitation?.Method switch
        {
            "REQUEST" => "IPM.Schedule.Meeting.Request",
            "CANCEL" => "IPM.Schedule.Meeting.Canceled",
            _ => "IPM.Note"
        }));
        if (invitation is { Method: "REQUEST" or "CANCEL" })
            elements.Add(DescribeInvitation(invitation));

        elements.Add(new XElement(Mail + "InternetCPID", 65001));
        elements.Add(CreateFlag(summary));
        elements.Add(new XElement(Mail + "ContentClass", invitation == null ? "urn:content-classes:message" : "urn:content-classes:calendarmessage"));
        elements.Add(new XElement(Base + "NativeBodyType", summary.HtmlBody != null ? 2 : 1));

        // Messages of a conversation refer to the first one.
        string conversation = envelope.InReplyTo ?? envelope.MessageId ?? subject;
        var conversationId = new XElement(Mail2 + "ConversationId");
        conversationId.AddAnnotation(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(conversation))[..16]);
        elements.Add(conversationId);

        return [.. elements.OfType<XElement>()];
    }

    private static XElement CreateFlag(IMessageSummary summary) => summary.Flags?.HasFlag(MessageFlags.Flagged) == true
        ? new XElement(Mail + "Flag", new XElement(Mail + "FlagStatus", 2), new XElement(Mail + "FlagType", "Flag for follow up"))
        : new XElement(Mail + "Flag");

    private static XElement DescribeInvitation(Invitation invitation)
    {
        EventData data = invitation.Event;
        string Utc(DateTime local) => FormatTime(new DateTimeOffset(data.AllDay ? DateTime.SpecifyKind(local, DateTimeKind.Utc) : CalendarItem.ToUtc(local, data.TimeZone)));

        return new XElement(Mail + "MeetingRequest",
            new XElement(Mail + "AllDayEvent", data.AllDay ? 1 : 0),
            new XElement(Mail + "StartTime", Utc(data.Start)),
            new XElement(Mail + "DtStamp", FormatTime(DateTimeOffset.UtcNow)),
            new XElement(Mail + "EndTime", Utc(data.End)),
            new XElement(Mail + "InstanceType", data.Recurrence == null ? 0 : 1),
            Optional(Mail + "Location", data.Location),
            new XElement(Mail + "Organizer", data.Organizer == null ? "" : new MailboxAddress(data.Organizer.Name, data.Organizer.Email).ToString()),
            new XElement(Mail + "ResponseRequested", 1),
            new XElement(Mail + "Sensitivity", data.Private ? 2 : 0),
            new XElement(Mail + "BusyStatus", 2),
            new XElement(Mail + "TimeZone", TimeZoneBlob.Create(CalendarItem.GetTimeZone(data.AllDay ? "UTC" : data.TimeZone), data.Start.Year)),
            new XElement(Mail + "GlobalObjId", CreateGlobalId(data.Uid)));
    }

    /// <summary>MS-ASEMAIL 2.2.2.38: an identifier from another program is wrapped in the format of Outlook.</summary>
    private static string CreateGlobalId(string uid)
    {
        byte[] header = [0x04, 0, 0, 0, 0x82, 0, 0xE0, 0, 0x74, 0xC5, 0xB7, 0x10, 0x1A, 0x82, 0xE0, 0x08];
        byte[] text = [.. "vCal-Uid"u8, 1, 0, 0, 0, .. Encoding.UTF8.GetBytes(uid), 0];
        return Convert.ToBase64String([.. header, .. new byte[20], .. BitConverter.GetBytes(text.Length), .. text]);
    }

    private static void AddAttachments(List<XElement?> elements, string folderId, IMessageSummary summary)
    {
        BodyPartBasic[] attachments = [.. summary.BodyParts.Where(part => part is not BodyPartText { IsAttachment: false } && !part.ContentType.IsMimeType("text", "calendar"))];
        if (attachments.Length == 0)
            return;

        elements.Add(new XElement(Base + "Attachments", attachments.Select(part => new XElement(Base + "Attachment",
            new XElement(Base + "DisplayName", part.FileName ?? (part.ContentType.IsMimeType("message", "rfc822") ? "message.eml" : "attachment")),
            new XElement(Base + "FileReference", $"{folderId}:{summary.UniqueId.Id}:{part.PartSpecifier}"),
            new XElement(Base + "Method", part.ContentType.IsMimeType("message", "rfc822") ? 5 : 1),
            new XElement(Base + "EstimatedDataSize", part.Octets),
            part.ContentId == null ? null : new XElement(Base + "ContentId", part.ContentId.Trim('<', '>')),
            part.ContentId != null && !part.IsAttachment ? new XElement(Base + "IsInline", 1) : null))));
    }

    private static async Task<XElement> CreateBodyAsync(IMailFolder folder, IMessageSummary summary, BodyOptions options, CancellationToken cancel)
    {
        // The whole message is only wanted for all messages with 2. With 1, it's for signed ones.
        if (options.Types.Contains(4) && options.MimeSupport == 2)
        {
            MimeMessage message = await folder.GetMessageAsync(summary.UniqueId, cancel);
            // The text is sent as UTF-8, so parts which are not ASCII must be encoded.
            message.Prepare(EncodingConstraint.SevenBit);
            using var prepared = new MemoryStream();
            await message.WriteToAsync(prepared, cancel);
            return ItemConverter.CreateBody(Encoding.UTF8.GetString(prepared.ToArray()), 4, options.GetLimit(4));
        }

        bool html = options.Types.Contains(2) && (summary.HtmlBody != null || !options.Types.Contains(1));

        if (html)
        {
            string text = summary.HtmlBody != null ? await Mailbox.GetTextAsync(folder, summary, summary.HtmlBody, cancel)
                : "<html><body><div style=\"white-space:pre-wrap\">" + System.Net.WebUtility.HtmlEncode(await Mailbox.GetTextAsync(folder, summary, summary.TextBody, cancel)) + "</div></body></html>";
            return ItemConverter.CreateBody(text, 2, options.GetLimit(2));
        }

        string plain = summary.TextBody != null ? await Mailbox.GetTextAsync(folder, summary, summary.TextBody, cancel) : MessageHtml.ToText(await Mailbox.GetTextAsync(folder, summary, summary.HtmlBody, cancel));
        return ItemConverter.CreateBody(plain, 1, options.GetLimit(1));
    }

    /// <summary>One kind of items. The versions tell whether an item has changed.</summary>
    private interface ISource
    {
        /// <summary>Does what the device asks for. Returns what the device has to know, if anything.</summary>
        Task<XElement?> ApplyAsync(XElement command, Dictionary<string, string> items, Dictionary<string, string> added, CancellationToken cancel);

        /// <summary>Returns null if the device has to begin again.</summary>
        Task<Dictionary<string, string>?> ListAsync(CancellationToken cancel);

        IEnumerable<KeyValuePair<string, string>> Sort(Dictionary<string, string> items);

        Task<XElement[]?> ReadAsync(string id, bool isChange, CancellationToken cancel);
    }

    private sealed class MessageSource(CommandHandler owner, string folderId, string path, CollectionState known, BodyOptions options, bool trash) : ISource
    {
        private static uint GetUid(string id) => uint.TryParse(id[(id.IndexOf(':') + 1)..], out uint uid) ? uid : 0;

        public Task<XElement?> ApplyAsync(XElement command, Dictionary<string, string> items, Dictionary<string, string> added, CancellationToken cancel)
        {
            string id = command.Element(Air + "ServerId")?.Value ?? "";
            uint uid = id.StartsWith(folderId + ":", StringComparison.Ordinal) ? GetUid(id) : 0;
            XElement Answer(int status, params object?[] content) => new(Air + command.Name.LocalName, new XElement(Air + "ServerId", id), new XElement(Air + "Status", status), content);

            return owner.Session.UseAsync(async client =>
            {
                IMailFolder folder = await Mailbox.GetFolderAsync(client, path, cancel);
                await folder.OpenAsync(FolderAccess.ReadWrite, cancel);

                // The number could belong to another message if the folder was created again.
                if (known.Validity != 0 && known.Validity != folder.UidValidity)
                    return Answer(8);
                if (uid == 0)
                    return Answer(8);

                UniqueId[] uids = [new UniqueId(uid)];

                switch (command.Name.LocalName)
                {
                    case "Change":
                        XElement? data = command.Element(Air + "ApplicationData");
                        if (data?.Element(Mail + "Read")?.Value is string read)
                            await (read == "1" ? folder.AddFlagsAsync(uids, MessageFlags.Seen, true, cancel) : folder.RemoveFlagsAsync(uids, MessageFlags.Seen, true, cancel));
                        if (data?.Element(Mail + "Flag") is { } flag)
                            await (flag.Element(Mail + "FlagStatus")?.Value == "2" ? folder.AddFlagsAsync(uids, MessageFlags.Flagged, true, cancel) : folder.RemoveFlagsAsync(uids, MessageFlags.Flagged, true, cancel));

                        // The device knows its own change, so it's not sent back.
                        if ((await folder.FetchAsync(uids, MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, cancel)).FirstOrDefault() is { } summary)
                            items[id] = GetVersion(summary);
                        return null;

                    case "Delete":
                        if (trash && Mailbox.GetRole(folder) != "trash")
                            await folder.MoveToAsync(uids, await Mailbox.GetRoleFolderAsync(client, "trash", cancel), cancel);
                        else
                            await Mailbox.RemoveAsync(folder, uids, cancel);
                        items.Remove(id);
                        return null;

                    case "Fetch":
                        try
                        {
                            return Answer(1, new XElement(Air + "ApplicationData", await DescribeMessageAsync(folder, folderId, await Mailbox.GetSummaryAsync(folder, uid, cancel), options, cancel)));
                        }
                        catch (UserException)
                        {
                            return Answer(8);
                        }

                    default:
                        return Answer(6);
                }
            }, cancel);
        }

        private static string GetVersion(IMessageSummary summary) =>
            (summary.Flags?.HasFlag(MessageFlags.Seen) == true ? "r" : "") + (summary.Flags?.HasFlag(MessageFlags.Flagged) == true ? "f" : "");

        public Task<Dictionary<string, string>?> ListAsync(CancellationToken cancel) => owner.Session.UseAsync(async client =>
        {
            IMailFolder folder = await Mailbox.GetFolderAsync(client, path, cancel);
            await folder.OpenAsync(FolderAccess.ReadOnly, cancel);

            if (known.Validity != 0 && known.Validity != folder.UidValidity)
                return null;
            known.Validity = folder.UidValidity;

            int days = known.Filter switch { 1 => 1, 2 => 3, 3 => 7, 4 => 14, 5 => 31, 6 => 92, 7 => 183, _ => 0 };
            IList<IMessageSummary> summaries;

            if (days > 0)
            {
                IList<UniqueId> found = await folder.SearchAsync(SearchQuery.DeliveredAfter(DateTime.UtcNow.AddDays(-days)), cancel);
                summaries = found.Count == 0 ? [] : await folder.FetchAsync(found, MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, cancel);
            }
            else
                summaries = folder.Count == 0 ? [] : await folder.FetchAsync(0, -1, MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, cancel);

            return (Dictionary<string, string>?)summaries.ToDictionary(summary => $"{folderId}:{summary.UniqueId.Id}", GetVersion);
        }, cancel);

        /// <summary>The newest messages are what the user wants to see first.</summary>
        public IEnumerable<KeyValuePair<string, string>> Sort(Dictionary<string, string> items) => items.OrderByDescending(pair => GetUid(pair.Key));

        public Task<XElement[]?> ReadAsync(string id, bool isChange, CancellationToken cancel) => owner.Session.UseAsync(async client =>
        {
            IMailFolder folder = await Mailbox.GetFolderAsync(client, path, cancel);
            if (!folder.IsOpen)
                await folder.OpenAsync(FolderAccess.ReadOnly, cancel);

            try
            {
                IMessageSummary summary = await Mailbox.GetSummaryAsync(folder, GetUid(id), cancel);

                // Only these can change.
                if (isChange)
                    return [new XElement(Mail + "Read", summary.Flags?.HasFlag(MessageFlags.Seen) == true ? 1 : 0), CreateFlag(summary)];

                return (XElement[]?)await DescribeMessageAsync(folder, folderId, summary, options, cancel);
            }
            catch (UserException)
            {
                // Removed by someone else in the meantime.
                return null;
            }
        }, cancel);
    }

    private abstract class ItemSource<T>(CommandHandler owner) : ISource where T : class
    {
        protected MailSession Session => owner.Session;

        protected abstract Task<List<(StoredItem Item, T Data)>> LoadAsync(CancellationToken cancel);
        protected abstract XElement[] Write(T data);
        protected abstract Task<StoredItem> SaveAsync(string? id, T? previous, XElement source, string? text, CancellationToken cancel);
        protected abstract Task DeleteAsync(string id, CancellationToken cancel);

        private List<(StoredItem Item, T Data)>? _items;

        public async Task<XElement?> ApplyAsync(XElement command, Dictionary<string, string> items, Dictionary<string, string> added, CancellationToken cancel)
        {
            string name = command.Name.LocalName;
            string id = command.Element(Air + "ServerId")?.Value ?? "";
            string clientId = command.Element(Air + "ClientId")?.Value ?? "";

            XElement Answer(int status, params object?[] content) => new(Air + name, clientId.Length > 0 ? new XElement(Air + "ClientId", clientId) : null,
                id.Length > 0 ? new XElement(Air + "ServerId", id) : null, new XElement(Air + "Status", status), content);

            if (name == "Delete")
            {
                await DeleteAsync(id, cancel);
                items.Remove(id);
                _items = null;
                return null;
            }

            if (name == "Add" && added.TryGetValue(clientId, out string? existing))
            {
                id = existing;
                return Answer(1);
            }

            T? previous = name == "Add" ? null : (await LoadAsync(cancel)).Find(pair => pair.Item.Id == id).Data;
            if (name != "Add" && previous == null)
                return Answer(8);

            if (name == "Fetch")
                return Answer(1, new XElement(Air + "ApplicationData", Write(previous!)));

            XElement data = command.Element(Air + "ApplicationData") ?? throw new InvalidDataException("There is no data.");
            XElement? body = data.Element(Base + "Body");
            string? text = body?.Element(Base + "Data")?.Value;
            if (body != null && body.Element(Base + "Type")?.Value == "2" && text != null)
                text = MessageHtml.ToText(text);

            try
            {
                StoredItem saved = await SaveAsync(name == "Add" ? null : id, previous, data, body == null ? null : text ?? "", cancel);
                id = saved.Id;
                items[id] = saved.Version.ToString(CultureInfo.InvariantCulture);
                _items = null;
            }
            catch (UserException)
            {
                return Answer(6);
            }

            if (name == "Change")
                return null;

            added[clientId] = id;
            return Answer(1);
        }

        private async Task<List<(StoredItem Item, T Data)>> GetAsync(CancellationToken cancel) => _items ??= await LoadAsync(cancel);

        public async Task<Dictionary<string, string>?> ListAsync(CancellationToken cancel) =>
            (await GetAsync(cancel)).ToDictionary(pair => pair.Item.Id, pair => pair.Item.Version.ToString(CultureInfo.InvariantCulture));

        public IEnumerable<KeyValuePair<string, string>> Sort(Dictionary<string, string> items) => items;

        public async Task<XElement[]?> ReadAsync(string id, bool isChange, CancellationToken cancel) =>
            (await GetAsync(cancel)).Find(pair => pair.Item.Id == id).Data is { } data ? Write(data) : null;
    }

    private sealed class EventSource(CommandHandler owner) : ItemSource<EventData>(owner)
    {
        protected override Task<List<(StoredItem Item, EventData Data)>> LoadAsync(CancellationToken cancel) => ItemService.GetEventsAsync(Session, cancel);

        protected override XElement[] Write(EventData data) => ItemConverter.Write(data, Session.User);

        // The device sends the invitations by itself.
        protected override Task<StoredItem> SaveAsync(string? id, EventData? previous, XElement source, string? text, CancellationToken cancel) =>
            ItemService.SaveEventAsync(Session, id, ItemConverter.ReadEvent(source, previous, text), false, cancel);

        protected override async Task DeleteAsync(string id, CancellationToken cancel)
        {
            if ((await LoadAsync(cancel)).Exists(pair => pair.Item.Id == id))
                await ItemService.DeleteEventAsync(Session, id, null, false, cancel);
        }
    }

    private sealed class ContactSource(CommandHandler owner) : ItemSource<ContactData>(owner)
    {
        protected override Task<List<(StoredItem Item, ContactData Data)>> LoadAsync(CancellationToken cancel) => ItemService.GetContactsAsync(Session, cancel);

        protected override XElement[] Write(ContactData data) => ItemConverter.Write(data);

        protected override Task<StoredItem> SaveAsync(string? id, ContactData? previous, XElement source, string? text, CancellationToken cancel) =>
            ItemService.SaveContactAsync(Session, ItemConverter.ReadContact(source, previous, text) with { Id = id ?? "" }, cancel);

        protected override Task DeleteAsync(string id, CancellationToken cancel) => ItemService.DeleteContactAsync(Session, id, cancel);
    }

    private MailSession Session => session;
}
