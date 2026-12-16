// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using hMailServer.Web.Items;
using hMailServer.Web.Mail;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;

namespace hMailServer.Web.ActiveSync;

/// <summary>The commands of MS-ASCMD, except for those which concern synchronization.</summary>
public sealed partial class CommandHandler(MailSession session, DeviceState state, DeviceStore store, ILogger logger)
{
    private static readonly XNamespace Hierarchy = "FolderHierarchy", Air = "AirSync", Base = "AirSyncBase", Mail = "Email", Mail2 = "Email2", Compose = "ComposeMail",
        Operations = "ItemOperations", MoveSpace = "Move", Estimate = "GetItemEstimate", Meeting = "MeetingResponse", PingSpace = "Ping", Policy = "Provision",
        Find = "Search", Gal = "GAL", Set = "Settings", Resolve = "ResolveRecipients";

    private const int CalendarType = 8, ContactsType = 9;
    private const string CalendarId = "calendar", ContactsId = "contacts";
    private const int MinHeartbeat = 60, MaxHeartbeat = 1770, MaxPingFolders = 100;
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(10);

    public async Task<XElement?> RunAsync(string command, XElement? request, CancellationToken cancel)
    {
        // Waits for a long time, and must not keep the device from doing anything else.
        if (command == "Ping")
            return await PingAsync(request, cancel);

        if (command == "Sync")
            return await SyncAsync(request, cancel);

        await state.Lock.WaitAsync(cancel);
        try
        {
            if (request == null && command != "Provision")
                throw new InvalidDataException("The request is empty.");

            return command switch
            {
                "Provision" => Provision(request),
                "FolderSync" => await FolderSyncAsync(request!, cancel),
                "FolderCreate" or "FolderDelete" or "FolderUpdate" => await ChangeFolderAsync(command, request!, cancel),
                "GetItemEstimate" => await EstimateAsync(request!, cancel),
                "MoveItems" => await MoveItemsAsync(request!, cancel),
                "SendMail" or "SmartReply" or "SmartForward" => await SendAsync(command, request!, cancel),
                "ItemOperations" => await ItemOperationsAsync(request!, cancel),
                "MeetingResponse" => await MeetingResponseAsync(request!, cancel),
                "Search" => await SearchAsync(request!, cancel),
                "Settings" => ReadSettings(request!),
                "ResolveRecipients" => await ResolveAsync(request!, cancel),
                _ => throw new InvalidDataException("Unknown command.")
            };
        }
        finally
        {
            state.Lock.Release();
        }
    }

    /// <summary>No rules are enforced on devices, but many refuse to continue without an answer.</summary>
    private static XElement Provision(XElement? request)
    {
        bool acknowledges = request?.Descendants(Policy + "Policy").Any(policy => policy.Element(Policy + "Status") != null) == true;

        return new XElement(Policy + "Provision",
            new XElement(Policy + "Status", 1),
            new XElement(Policy + "Policies",
                new XElement(Policy + "Policy",
                    new XElement(Policy + "PolicyType", "MS-EAS-Provisioning-WBXML"),
                    new XElement(Policy + "Status", 1),
                    new XElement(Policy + "PolicyKey", RandomNumberGenerator.GetInt32(1, int.MaxValue)),
                    acknowledges ? null : new XElement(Policy + "Data",
                        new XElement(Policy + "EASProvisionDoc",
                            new XElement(Policy + "DevicePasswordEnabled", 0),
                            new XElement(Policy + "AttachmentsEnabled", 1))))));
    }

    private static string CreateFolderId(string path) => "f" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path)), 0, 6);

    private static int GetFolderType(string role) => role switch { "inbox" => 2, "drafts" => 3, "trash" => 4, "sent" => 5, _ => 12 };

    private async Task<Dictionary<string, FolderState>> ReadFoldersAsync(CancellationToken cancel)
    {
        var folders = new Dictionary<string, FolderState>
        {
            [CalendarId] = new() { Path = CalendarId, Name = "Calendar", Type = CalendarType },
            [ContactsId] = new() { Path = ContactsId, Name = "Contacts", Type = ContactsType }
        };

        await session.UseAsync(async client =>
        {
            // Devices need these from the beginning.
            foreach (string role in (string[])["drafts", "sent", "trash"])
                await Mailbox.GetRoleFolderAsync(client, role, cancel);

            List<IMailFolder> all = await Mailbox.GetFoldersAsync(client, cancel);
            var types = new HashSet<int>();

            foreach (IMailFolder folder in all)
            {
                if (ItemStore.IsItemFolder(folder))
                    continue;

                int type = GetFolderType(Mailbox.GetRole(folder));
                if (type != 12 && !types.Add(type))
                    type = 12;

                string parent = folder.ParentFolder is { FullName.Length: > 0 } item && all.Exists(other => other.FullName == item.FullName) ? CreateFolderId(item.FullName) : "0";
                folders[CreateFolderId(folder.FullName)] = new FolderState { Path = folder.FullName, Name = folder.Name, Parent = parent, Type = type };
            }
        }, cancel);

        return folders;
    }

    private async Task<XElement> FolderSyncAsync(XElement request, CancellationToken cancel)
    {
        string key = request.Element(Hierarchy + "SyncKey")?.Value ?? "0";

        if (key == "0")
        {
            state.Folders.Clear();
            state.Collections.Clear();
            state.FolderKey = 0;
        }
        else if (key != state.FolderKey.ToString())
        {
            return new XElement(Hierarchy + "FolderSync", new XElement(Hierarchy + "Status", 9));
        }

        Dictionary<string, FolderState> current = await ReadFoldersAsync(cancel);
        var changes = new List<XElement>();

        foreach ((string id, FolderState folder) in current)
        {
            if (!state.Folders.TryGetValue(id, out FolderState? known))
                changes.Add(DescribeFolder("Add", id, folder));
            else if (known.Name != folder.Name || known.Parent != folder.Parent || known.Type != folder.Type)
                changes.Add(DescribeFolder("Update", id, folder));
        }

        foreach (string id in state.Folders.Keys.Where(id => !current.ContainsKey(id)))
        {
            changes.Add(new XElement(Hierarchy + "Delete", new XElement(Hierarchy + "ServerId", id)));
            state.Collections.Remove(id);
        }

        if (changes.Count > 0 || state.FolderKey == 0)
            state.FolderKey++;
        state.Folders = current;
        store.Save(state);

        return new XElement(Hierarchy + "FolderSync",
            new XElement(Hierarchy + "Status", 1),
            new XElement(Hierarchy + "SyncKey", state.FolderKey),
            new XElement(Hierarchy + "Changes", new XElement(Hierarchy + "Count", changes.Count), changes));
    }

    private static XElement DescribeFolder(string change, string id, FolderState folder) =>
        new(Hierarchy + change, new XElement(Hierarchy + "ServerId", id), new XElement(Hierarchy + "ParentId", folder.Parent),
            new XElement(Hierarchy + "DisplayName", folder.Name), new XElement(Hierarchy + "Type", folder.Type));

    private async Task<XElement> ChangeFolderAsync(string command, XElement request, CancellationToken cancel)
    {
        XElement Answer(int status, params object?[] content) => new(Hierarchy + command, new XElement(Hierarchy + "Status", status), content);

        if (request.Element(Hierarchy + "SyncKey")?.Value != state.FolderKey.ToString())
            return Answer(9);

        string id = request.Element(Hierarchy + "ServerId")?.Value ?? "";
        string parent = request.Element(Hierarchy + "ParentId")?.Value ?? "0";
        string name = request.Element(Hierarchy + "DisplayName")?.Value ?? "";
        state.Folders.TryGetValue(id, out FolderState? folder);

        // Folders with a purpose can't be changed.
        if (command != "FolderCreate" && folder?.Type != 12)
            return Answer(folder == null ? 4 : 3);
        if (parent != "0" && (!state.Folders.TryGetValue(parent, out FolderState? above) || above.Type is CalendarType or ContactsType))
            return Answer(5);

        string? parentPath = parent == "0" ? null : state.Folders[parent].Path;
        string? newId = null;

        try
        {
            await session.UseAsync(async client =>
            {
                switch (command)
                {
                    case "FolderCreate":
                        newId = CreateFolderId((await Mailbox.CreateFolderAsync(client, parentPath, name, cancel)).FullName);
                        break;
                    case "FolderDelete":
                        await (await Mailbox.GetFolderAsync(client, folder!.Path, cancel)).DeleteAsync(cancel);
                        break;
                    case "FolderUpdate":
                        IMailFolder target = parentPath == null ? client.GetFolder(client.PersonalNamespaces[0]) : await Mailbox.GetFolderAsync(client, parentPath, cancel);
                        await (await Mailbox.GetFolderAsync(client, folder!.Path, cancel)).RenameAsync(target, name, cancel);
                        break;
                }
            }, cancel);
        }
        catch (Exception error) when (error is ImapCommandException or UserException or ArgumentException)
        {
            return Answer(error is UserException ? 10 : 2);
        }

        // A folder has another identifier when it's renamed, so the device has to read the folders
        // again, which the old key makes it do.
        if (command == "FolderUpdate")
        {
            state.FolderKey++;
            store.Save(state);
            return Answer(1, new XElement(Hierarchy + "SyncKey", state.FolderKey));
        }

        if (command == "FolderDelete")
        {
            state.Folders.Remove(id);
            state.Collections.Remove(id);
        }
        else
        {
            Dictionary<string, FolderState> current = await ReadFoldersAsync(cancel);
            if (current.TryGetValue(newId!, out FolderState? created))
                state.Folders[newId!] = created;
        }

        state.FolderKey++;
        store.Save(state);
        return Answer(1, new XElement(Hierarchy + "SyncKey", state.FolderKey), newId == null ? null : new XElement(Hierarchy + "ServerId", newId));
    }

    private async Task<XElement> MoveItemsAsync(XElement request, CancellationToken cancel)
    {
        var answer = new XElement(MoveSpace + "MoveItems");

        foreach (XElement move in request.Elements(MoveSpace + "Move"))
        {
            string source = move.Element(MoveSpace + "SrcMsgId")?.Value ?? "";
            string target = move.Element(MoveSpace + "DstFldId")?.Value ?? "";
            int status = 1;
            string? newId = null;

            if (ParseMessageId(source) is not ({ } folder, uint uid))
                status = 1;
            else if (!state.Folders.TryGetValue(target, out FolderState? destination) || destination.Type is CalendarType or ContactsType)
                status = 2;
            else if (destination.Path == folder.Path)
                status = 4;
            else
            {
                newId = await session.UseAsync(async client =>
                {
                    IMailFolder from = await Mailbox.GetFolderAsync(client, folder.Path, cancel);
                    await from.OpenAsync(FolderAccess.ReadWrite, cancel);
                    IMailFolder to = await Mailbox.GetFolderAsync(client, destination.Path, cancel);
                    UniqueId? moved = await from.MoveToAsync(new UniqueId(uid), to, cancel);
                    return moved == null ? source : $"{target}:{moved.Value.Id}";
                }, cancel);
                status = 3;
            }

            answer.Add(new XElement(MoveSpace + "Response", new XElement(MoveSpace + "SrcMsgId", source), new XElement(MoveSpace + "Status", status),
                newId == null ? null : new XElement(MoveSpace + "DstMsgId", newId)));
        }

        return answer;
    }

    private (FolderState Folder, uint Uid)? ParseMessageId(string id)
    {
        string[] parts = id.Split(':');
        return parts.Length >= 2 && state.Folders.TryGetValue(parts[0], out FolderState? folder) && uint.TryParse(parts[1], out uint uid) ? (folder, uid) : null;
    }

    private async Task<XElement?> SendAsync(string command, XElement request, CancellationToken cancel)
    {
        XElement Fail(int status) => new(Compose + command, new XElement(Compose + "Status", status));

        byte[]? data = request.Element(Compose + "MIME")?.Annotation<byte[]>() ?? (request.Element(Compose + "MIME")?.Value is { Length: > 0 } text ? Encoding.UTF8.GetBytes(text) : null);
        if (data == null)
            return Fail(103);

        MimeMessage message = await MimeMessage.LoadAsync(new MemoryStream(data), cancel);

        // The device decides about the name, but not about the address.
        string name = message.From.Mailboxes.FirstOrDefault()?.Name ?? "";
        message.From.Clear();
        message.From.Add(new MailboxAddress(name, session.User));
        message.Sender = null;

        if (command != "SendMail" && request.Element(Compose + "ReplaceMime") == null)
        {
            XElement? source = request.Element(Compose + "Source");
            if (ParseMessageId(source?.Element(Compose + "ItemId")?.Value ?? source?.Element(Compose + "LongId")?.Value ?? "") is not ({ } folder, uint uid))
                return Fail(150);

            MimeMessage original = await session.UseAsync(async client =>
            {
                IMailFolder from = await Mailbox.GetFolderAsync(client, folder.Path, cancel);
                await from.OpenAsync(FolderAccess.ReadWrite, cancel);
                MimeMessage found = await from.GetMessageAsync(new UniqueId(uid), cancel);
                if (command == "SmartReply")
                    await from.AddFlagsAsync(new UniqueId(uid), MessageFlags.Answered, true, cancel);
                return found;
            }, cancel);

            AddOriginal(message, original, command == "SmartForward");
        }

        if (!message.GetRecipients(true).Any())
            return Fail(119);

        try
        {
            if (request.Element(Compose + "SaveInSentItems") == null)
                await session.SendAsync(message, cancel);
            else if (!await Mailbox.SendAsync(session, message, cancel))
                logger.LogWarning("A message of {User} was sent, but the copy could not be saved.", session.User);
        }
        catch (Exception error) when (error is MailKit.Net.Smtp.SmtpCommandException or MailKit.Net.Smtp.SmtpProtocolException)
        {
            logger.LogWarning("A message of a device was not accepted. {Message}", error.Message);
            return Fail(120);
        }

        // No content means that the message was sent.
        return null;
    }

    /// <summary>The device only sends what the user has written, and the server adds the rest.</summary>
    private static void AddOriginal(MimeMessage message, MimeMessage original, bool forward)
    {
        string header = $"{original.From} - {original.Date:yyyy-MM-dd HH:mm}\n{original.Subject}";
        string text = (message.TextBody ?? MessageHtml.ToText(message.HtmlBody ?? "")) + "\n\n-----\n" + header + "\n\n" + (original.TextBody ?? MessageHtml.ToText(original.HtmlBody ?? ""));

        string written = message.HtmlBody ?? "<div style=\"white-space:pre-wrap\">" + WebUtility.HtmlEncode(message.TextBody ?? "") + "</div>";
        string quoted = original.HtmlBody is { } html ? MessageHtml.CleanOutgoing(html) : "<div style=\"white-space:pre-wrap\">" + WebUtility.HtmlEncode(original.TextBody ?? "") + "</div>";

        var builder = new BodyBuilder
        {
            TextBody = text,
            HtmlBody = written + "<br><hr><p>" + WebUtility.HtmlEncode(header).Replace("\n", "<br>") + "</p>" + quoted
        };

        foreach (MimeEntity attachment in message.Attachments)
            builder.Attachments.Add(attachment);

        if (forward)
        {
            foreach (MimeEntity attachment in original.Attachments)
                builder.Attachments.Add(attachment);
        }

        // Pictures within the original text.
        foreach (MimePart picture in original.BodyParts.OfType<MimePart>().Where(part => part.ContentId != null && !part.IsAttachment && part.ContentType.IsMimeType("image", "*")))
            builder.LinkedResources.Add(picture);

        message.Body = builder.ToMessageBody();
    }

    private async Task<XElement> ItemOperationsAsync(XElement request, CancellationToken cancel)
    {
        var responses = new XElement(Operations + "Response");

        foreach (XElement operation in request.Elements())
        {
            if (operation.Name == Operations + "Fetch")
                responses.Add(await FetchAsync(operation, cancel));
            else if (operation.Name == Operations + "EmptyFolderContents")
                responses.Add(await EmptyFolderAsync(operation, cancel));
        }

        return new XElement(Operations + "ItemOperations", new XElement(Operations + "Status", 1), responses);
    }

    private async Task<XElement> EmptyFolderAsync(XElement operation, CancellationToken cancel)
    {
        string id = operation.Element(Air + "CollectionId")?.Value ?? "";
        bool allowed = state.Folders.TryGetValue(id, out FolderState? folder) && folder.Type == 4;

        if (allowed)
        {
            await session.UseAsync(async client =>
            {
                IMailFolder trash = await Mailbox.GetFolderAsync(client, folder!.Path, cancel);
                await trash.OpenAsync(FolderAccess.ReadWrite, cancel);
                if (trash.Count > 0)
                    await Mailbox.RemoveAsync(trash, [.. (await trash.FetchAsync(0, -1, MessageSummaryItems.UniqueId, cancel)).Select(summary => summary.UniqueId)], cancel);
            }, cancel);
        }

        return new XElement(Operations + "EmptyFolderContents", new XElement(Operations + "Status", allowed ? 1 : 2), new XElement(Air + "CollectionId", id));
    }

    private async Task<XElement> FetchAsync(XElement operation, CancellationToken cancel)
    {
        string? reference = operation.Element(Base + "FileReference")?.Value;
        string id = operation.Element(Air + "ServerId")?.Value ?? operation.Element(Find + "LongId")?.Value ?? "";

        XElement Answer(int status, params object?[] content) => new(Operations + "Fetch", new XElement(Operations + "Status", status), content);

        if (reference != null)
        {
            string[] parts = reference.Split(':');
            if (parts.Length != 3 || ParseMessageId(reference) is not ({ } folder, uint uid))
                return Answer(15);

            (string Type, byte[] Content)? file = await session.UseAsync(client => ReadAttachmentAsync(client, folder.Path, uid, parts[2], cancel), cancel);
            if (file == null)
                return Answer(15);

            return Answer(1, new XElement(Base + "FileReference", reference), new XElement(Operations + "Properties",
                new XElement(Base + "ContentType", file.Value.Type), new XElement(Operations + "Data", Convert.ToBase64String(file.Value.Content))));
        }

        if (ParseMessageId(id) is not ({ } source, uint message))
            return Answer(6);

        BodyOptions options = BodyOptions.Read(operation.Element(Operations + "Options"));
        XElement[]? properties = await session.UseAsync(async client =>
        {
            IMailFolder folder = await Mailbox.GetFolderAsync(client, source.Path, cancel);
            await folder.OpenAsync(FolderAccess.ReadOnly, cancel);
            try
            {
                return await DescribeMessageAsync(folder, id.Split(':')[0], await Mailbox.GetSummaryAsync(folder, message, cancel), options, cancel);
            }
            catch (UserException)
            {
                return null;
            }
        }, cancel);

        return properties == null ? Answer(6)
            : Answer(1, new XElement(Air + "CollectionId", id.Split(':')[0]), new XElement(Air + "ServerId", id), new XElement(Air + "Class", "Email"), new XElement(Operations + "Properties", properties));
    }

    private static async Task<(string, byte[])?> ReadAttachmentAsync(ImapClient client, string path, uint uid, string part, CancellationToken cancel)
    {
        IMailFolder folder = await Mailbox.GetFolderAsync(client, path, cancel);
        await folder.OpenAsync(FolderAccess.ReadOnly, cancel);

        IMessageSummary summary;
        try
        {
            summary = await Mailbox.GetSummaryAsync(folder, uid, cancel);
        }
        catch (UserException)
        {
            return null;
        }

        if (summary.BodyParts.FirstOrDefault(item => item.PartSpecifier == part) is not { } found)
            return null;

        MimeEntity entity = await folder.GetBodyPartAsync(summary.UniqueId, found, cancel);
        var content = new MemoryStream();
        if (entity is MimePart { Content: not null } file)
            await file.Content.DecodeToAsync(content, cancel);
        else if (entity is MessagePart { Message: not null } message)
            await message.Message.WriteToAsync(content, cancel);

        return (entity.ContentType.MimeType, content.ToArray());
    }

    private async Task<XElement> MeetingResponseAsync(XElement request, CancellationToken cancel)
    {
        var answer = new XElement(Meeting + "MeetingResponse");

        foreach (XElement item in request.Elements(Meeting + "Request"))
        {
            string id = item.Element(Meeting + "RequestId")?.Value ?? "";
            string? choice = item.Element(Meeting + "UserResponse")?.Value switch { "1" => "accepted", "2" => "tentative", "3" => "declined", _ => null };
            Invitation? invitation = null;

            if (choice != null && ParseMessageId(id) is ({ } folder, uint uid))
                invitation = await session.UseAsync(async client => (await Mailbox.ReadMessageAsync(session, client, folder.Path, uid, cancel)).Invitation, cancel);

            if (invitation?.Method != "REQUEST")
            {
                answer.Add(new XElement(Meeting + "Result", new XElement(Meeting + "RequestId", id), new XElement(Meeting + "Status", 2)));
                continue;
            }

            // The device sends the answer to the organizer by itself.
            string eventId;
            try
            {
                eventId = await ItemService.AnswerAsync(session, invitation, choice!, false, cancel);
            }
            catch (UserException)
            {
                answer.Add(new XElement(Meeting + "Result", new XElement(Meeting + "RequestId", id), new XElement(Meeting + "Status", 2)));
                continue;
            }

            answer.Add(new XElement(Meeting + "Result", new XElement(Meeting + "RequestId", id), new XElement(Meeting + "Status", 1),
                choice == "declined" ? null : new XElement(Meeting + "CalendarId", eventId)));
        }

        return answer;
    }

    private async Task<XElement> SearchAsync(XElement request, CancellationToken cancel)
    {
        XElement storeElement = request.Element(Find + "Store") ?? throw new InvalidDataException("There is no store.");
        string name = storeElement.Element(Find + "Name")?.Value ?? "";
        var results = new List<XElement>();

        string[] range = (storeElement.Element(Find + "Options")?.Element(Find + "Range")?.Value ?? "0-49").Split('-');
        int first = int.TryParse(range[0], out int a) ? Math.Max(0, a) : 0;
        int last = range.Length > 1 && int.TryParse(range[1], out int b) ? Math.Min(b, first + 99) : first + 49;

        if (name.Equals("GAL", StringComparison.OrdinalIgnoreCase))
        {
            string text = storeElement.Element(Find + "Query")?.Value ?? "";
            foreach ((_, ContactData contact) in await ItemService.GetContactsAsync(session, cancel))
            {
                if (text.Length >= 2 && contact.Emails.Length > 0 && Matches(contact, text))
                {
                    results.Add(new XElement(Find + "Properties", new XElement(Gal + "DisplayName", contact.DisplayName), Optional(Gal + "Phone", contact.WorkPhone), Optional(Gal + "Title", contact.JobTitle),
                        Optional(Gal + "Company", contact.Company), Optional(Gal + "FirstName", contact.FirstName), Optional(Gal + "LastName", contact.LastName),
                        Optional(Gal + "MobilePhone", contact.Mobile), new XElement(Gal + "EmailAddress", contact.Emails[0])));
                }
            }
        }
        else if (name.Equals("Mailbox", StringComparison.OrdinalIgnoreCase))
        {
            string text = storeElement.Descendants(Find + "FreeText").FirstOrDefault()?.Value ?? "";
            string? only = storeElement.Descendants(Air + "CollectionId").FirstOrDefault()?.Value;
            BodyOptions options = BodyOptions.Read(storeElement.Element(Find + "Options"));

            if (text.Length > 0)
            {
                foreach ((string id, FolderState folder) in state.Folders.Where(pair => only == null ? pair.Value.Type is 2 or 5 or 12 : pair.Key == only))
                {
                    if (folder.Type is CalendarType or ContactsType)
                        continue;

                    await session.UseAsync(async client =>
                    {
                        IMailFolder source = await Mailbox.GetFolderAsync(client, folder.Path, cancel);
                        await source.OpenAsync(FolderAccess.ReadOnly, cancel);
                        foreach (UniqueId uid in (await source.SearchAsync(SearchQuery.SubjectContains(text).Or(SearchQuery.FromContains(text)).Or(SearchQuery.BodyContains(text)), cancel)).OrderByDescending(uid => uid.Id).Take(last + 1))
                        {
                            results.Add(new XElement(Air + "Class", "Email"));
                            results.Add(new XElement(Find + "LongId", $"{id}:{uid.Id}"));
                            results.Add(new XElement(Air + "CollectionId", id));
                            results.Add(new XElement(Find + "Properties", await DescribeMessageAsync(source, id, await Mailbox.GetSummaryAsync(source, uid.Id, cancel), options, cancel)));
                        }
                    }, cancel);
                }
            }

            // One result is four elements.
            results = [.. results.Chunk(4).Select(chunk => new XElement(Find + "Result", chunk))];
        }

        int total = results.Count;
        XElement[] page = [.. results.Skip(first).Take(last - first + 1).Select(item => item.Name == Find + "Result" ? item : new XElement(Find + "Result", item))];

        return new XElement(Find + "Search", new XElement(Find + "Status", 1), new XElement(Find + "Response", new XElement(Find + "Store", new XElement(Find + "Status", 1),
            page.Length > 0 ? page : [new XElement(Find + "Result")],
            page.Length > 0 ? new XElement(Find + "Range", $"{first}-{first + page.Length - 1}") : null, page.Length > 0 ? new XElement(Find + "Total", total) : null)));
    }

    private static XElement? Optional(XName name, string value) => value.Length > 0 ? new XElement(name, value) : null;

    private static bool Matches(ContactData contact, string text) =>
        contact.DisplayName.Contains(text, StringComparison.CurrentCultureIgnoreCase) || contact.Emails.Any(email => email.Contains(text, StringComparison.OrdinalIgnoreCase));

    private async Task<XElement> ResolveAsync(XElement request, CancellationToken cancel)
    {
        List<(StoredItem Item, ContactData Data)> contacts = await ItemService.GetContactsAsync(session, cancel);

        return new XElement(Resolve + "ResolveRecipients", new XElement(Resolve + "Status", 1), request.Elements(Resolve + "To").Take(100).Select(to =>
        {
            ContactData[] found = [.. contacts.Select(pair => pair.Data).Where(contact => contact.Emails.Length > 0 && Matches(contact, to.Value)).Take(20)];
            return new XElement(Resolve + "Response", new XElement(Resolve + "To", to.Value), new XElement(Resolve + "Status", found.Length == 1 ? 1 : found.Length == 0 ? 4 : 2),
                new XElement(Resolve + "RecipientCount", found.Length), found.Select(contact => new XElement(Resolve + "Recipient", new XElement(Resolve + "Type", 2),
                    new XElement(Resolve + "DisplayName", contact.DisplayName), new XElement(Resolve + "EmailAddress", contact.Emails[0]))));
        }));
    }

    private XElement ReadSettings(XElement request)
    {
        var answer = new XElement(Set + "Settings", new XElement(Set + "Status", 1));

        if (request.Element(Set + "DeviceInformation") != null)
            answer.Add(new XElement(Set + "DeviceInformation", new XElement(Set + "Status", 1)));

        if (request.Element(Set + "UserInformation") != null)
        {
            answer.Add(new XElement(Set + "UserInformation", new XElement(Set + "Status", 1), new XElement(Set + "Get", new XElement(Set + "Accounts", new XElement(Set + "Account",
                new XElement(Set + "EmailAddresses", new XElement(Set + "SMTPAddress", session.User), new XElement(Set + "PrimarySmtpAddress", session.User)))))));
        }

        // The automatic reply is set in the browser, so it's reported as not available here.
        if (request.Element(Set + "Oof") is { } oof)
            answer.Add(new XElement(Set + "Oof", new XElement(Set + "Status", oof.Element(Set + "Get") != null ? 1 : 2), oof.Element(Set + "Get") != null ? new XElement(Set + "Get", new XElement(Set + "OofState", 0)) : null));

        return answer;
    }
}
