// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using hMailServer.Web.Admin;
using hMailServer.Web.Items;
using hMailServer.Web.Mail;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;

namespace hMailServer.Web;

public sealed record LogonRequest(string User, string Password);
public sealed record FolderRequest(string? Parent, string Name);
public sealed record PathRequest(string Path, string? Name);
public sealed record FlagRequest(string Folder, uint[] Uids, string Flag, bool Set);
public sealed record MoveRequest(string Folder, uint[] Uids, string Target);
public sealed record EventRequest(string? Id, EventData Event, bool Notify, DateTime? Occurrence);
public sealed record AnswerRequest(string Folder, uint Uid, string Status);
public sealed record PasswordRequest(string Current, string New);
public sealed record QueueRequest(long Id, bool Remove);

/// <summary>What the pages in the browser call.</summary>
public static class Api
{
    private const int MaxUids = 1000;

    public static void Map(WebApplication app, WebOptions options)
    {
        RouteGroupBuilder api = app.MapGroup("/api");

        api.MapPost("/logon", async (LogonRequest request, HttpContext context, SessionStore store) =>
        {
            (string id, MailSession session) = await store.LogonAsync(request.User, request.Password, GetAddress(context), context.RequestAborted);

            context.Response.Cookies.Append(SessionStore.CookieName, id, new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/"
            });

            return GetUser(session, options);
        });

        api.MapPost("/logoff", async (HttpContext context, SessionStore store) =>
        {
            await store.LogoffAsync(context.Request.Cookies[SessionStore.CookieName]);
            context.Response.Cookies.Delete(SessionStore.CookieName);
        });

        RouteGroupBuilder user = api.MapGroup("").AddEndpointFilter(async (context, next) =>
        {
            SessionStore store = context.HttpContext.RequestServices.GetRequiredService<SessionStore>();
            MailSession? session = store.Find(context.HttpContext.Request.Cookies[SessionStore.CookieName]);
            if (session == null)
                return Results.Json(new { error = "loggedOff" }, statusCode: 401);

            // What the page does by itself does not keep the user logged on.
            if (!context.HttpContext.Request.Headers.ContainsKey("X-hMail-Background"))
                session.Touch();

            context.HttpContext.Items[typeof(MailSession)] = session;
            return await next(context);
        });

        user.MapGet("/me", (HttpContext context) => GetUser(Session(context), options));

        MapMail(user, options);
        MapItems(user);

        if (options.EnableAdministration)
            MapAdministration(user);
    }

    private static object GetUser(MailSession session, WebOptions options) =>
        new { user = session.User, administrator = session.IsServerAdministrator, administration = options.EnableAdministration, maxMegabytes = options.MaxMessageMegabytes };

    public static string GetAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "";

    private static MailSession Session(HttpContext context) => (MailSession)context.Items[typeof(MailSession)]!;

    private static void MapMail(RouteGroupBuilder user, WebOptions options)
    {
        user.MapGet("/folders", (HttpContext context, CancellationToken cancel) => Session(context).UseAsync(client => Mailbox.ListFoldersAsync(client, cancel), cancel));

        user.MapPost("/folders", (FolderRequest request, HttpContext context, CancellationToken cancel) => Session(context).UseAsync(async client =>
            new { path = (await Mailbox.CreateFolderAsync(client, request.Parent, request.Name, cancel)).FullName }, cancel));

        user.MapPost("/folders/rename", (PathRequest request, HttpContext context, CancellationToken cancel) => Session(context).UseAsync(async client =>
        {
            IMailFolder folder = await GetOwnFolderAsync(client, request.Path, cancel);
            string name = request.Name?.Trim() ?? "";
            if (name.Length is 0 or > 100 || name.Contains(folder.DirectorySeparator) || name.Any(char.IsControl))
                throw new UserException(HttpStatusCode.BadRequest, "badFolderName");
            await folder.RenameAsync(folder.ParentFolder!, name, cancel);
        }, cancel));

        user.MapPost("/folders/delete", (PathRequest request, HttpContext context, CancellationToken cancel) => Session(context).UseAsync(async client =>
            await (await GetOwnFolderAsync(client, request.Path, cancel)).DeleteAsync(cancel), cancel));

        user.MapPost("/folders/empty", (PathRequest request, HttpContext context, CancellationToken cancel) => Session(context).UseAsync(async client =>
        {
            IMailFolder folder = await Mailbox.GetFolderAsync(client, request.Path, cancel);
            if (Mailbox.GetRole(folder) is not ("trash" or "junk"))
                throw new UserException(HttpStatusCode.BadRequest, "folderInUse");

            await folder.OpenAsync(FolderAccess.ReadWrite, cancel);
            if (folder.Count > 0)
                await Mailbox.RemoveAsync(folder, [.. (await folder.FetchAsync(0, -1, MessageSummaryItems.UniqueId, cancel)).Select(summary => summary.UniqueId)], cancel);
        }, cancel));

        user.MapGet("/messages", (string folder, int? skip, int? take, string? filter, string? q, HttpContext context, CancellationToken cancel) =>
            Session(context).UseAsync(client => Mailbox.ListMessagesAsync(client, folder, skip ?? 0, take ?? 50, filter, q, cancel), cancel));

        user.MapGet("/message", (string folder, uint uid, HttpContext context, CancellationToken cancel) =>
            Session(context).UseAsync(client => Mailbox.ReadMessageAsync(Session(context), client, folder, uid, cancel), cancel));

        user.MapGet("/message/html", async (string folder, uint uid, bool? images, HttpContext context, CancellationToken cancel) =>
        {
            string document = await Session(context).UseAsync(async client =>
            {
                IMailFolder source = await Mailbox.GetFolderAsync(client, folder, cancel);
                await source.OpenAsync(FolderAccess.ReadOnly, cancel);
                IMessageSummary summary = await Mailbox.GetSummaryAsync(source, uid, cancel);

                if (summary.HtmlBody == null)
                    return MessageHtml.CreateDocumentFromText(await Mailbox.GetTextAsync(source, summary, summary.TextBody, cancel));

                return MessageHtml.CreateDocument(await Mailbox.GetTextAsync(source, summary, summary.HtmlBody, cancel), images == true,
                    content => $"/api/attachment?folder={Uri.EscapeDataString(folder)}&uid={uid}&cid={Uri.EscapeDataString(content)}");
            }, cancel);

            // This document comes from someone else, so it gets no rights at all.
            string sources = images == true ? "'self' data: https: http:" : "'self' data:";
            context.Response.Headers.ContentSecurityPolicy = $"default-src 'none'; img-src {sources}; style-src 'unsafe-inline'; frame-ancestors 'self'; sandbox allow-same-origin allow-popups allow-popups-to-escape-sandbox";
            return Results.Content(document, "text/html; charset=utf-8");
        });

        user.MapGet("/attachment", async (string folder, uint uid, string? part, string? cid, HttpContext context, CancellationToken cancel) =>
        {
            MimeEntity entity = await Session(context).UseAsync(async client =>
            {
                IMailFolder source = await Mailbox.GetFolderAsync(client, folder, cancel);
                await source.OpenAsync(FolderAccess.ReadOnly, cancel);
                IMessageSummary summary = await Mailbox.GetSummaryAsync(source, uid, cancel);

                BodyPartBasic? found = summary.BodyParts.FirstOrDefault(item => cid != null ? item.ContentId?.Trim('<', '>') == cid : item.PartSpecifier == part);
                if (found == null || (cid != null && !found.ContentType.IsMimeType("image", "*")))
                    throw new UserException(HttpStatusCode.NotFound, "messageNotFound");

                return await source.GetBodyPartAsync(summary.UniqueId, found, cancel);
            }, cancel);

            var content = new MemoryStream();
            if (entity is MimePart { Content: not null } file)
                await file.Content.DecodeToAsync(content, cancel);
            else if (entity is MessagePart { Message: not null } message)
                await message.Message.WriteToAsync(content, cancel);
            content.Position = 0;

            // A document from a message must not run as a page of this site, so only pictures are shown.
            bool picture = cid != null && entity.ContentType.MimeType is "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/bmp";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
            return picture
                ? Results.File(content, entity.ContentType.MimeType)
                : Results.File(content, "application/octet-stream", (entity as MimePart)?.FileName ?? (entity is MessagePart ? "message.eml" : "attachment"));
        });

        user.MapPost("/messages/flag", (FlagRequest request, HttpContext context, CancellationToken cancel) => Session(context).UseAsync(async client =>
        {
            MessageFlags flag = request.Flag switch
            {
                "read" => MessageFlags.Seen,
                "flagged" => MessageFlags.Flagged,
                "answered" => MessageFlags.Answered,
                _ => throw new UserException(HttpStatusCode.BadRequest, "badRequest")
            };

            IMailFolder folder = await Mailbox.GetFolderAsync(client, request.Folder, cancel);
            await folder.OpenAsync(FolderAccess.ReadWrite, cancel);
            UniqueId[] uids = GetUids(request.Uids);
            if (uids.Length > 0)
                await (request.Set ? folder.AddFlagsAsync(uids, flag, true, cancel) : folder.RemoveFlagsAsync(uids, flag, true, cancel));
        }, cancel));

        user.MapPost("/messages/move", (MoveRequest request, HttpContext context, CancellationToken cancel) =>
            Session(context).UseAsync(client => Mailbox.MoveAsync(client, request.Folder, [.. GetUids(request.Uids).Select(uid => uid.Id)], request.Target, cancel), cancel));

        user.MapPost("/send", async (HttpContext context, ILogger<SessionStore> logger, CancellationToken cancel) =>
        {
            IFormCollection form = await context.Request.ReadFormAsync(cancel);
            MailSession session = Session(context);
            MimeMessage message = await CreateMessageAsync(session, form, false, cancel);

            if (!message.GetRecipients(true).Any())
                throw new UserException(HttpStatusCode.BadRequest, "noRecipients");

            bool saved = await Mailbox.SendAsync(session, message, cancel);

            // The message was sent. An error from here on would make the user send it again.
            try
            {
                await session.UseAsync(async client =>
                {
                    // The draft is the only copy if the other one could not be saved.
                    if (saved)
                        await RemoveDraftAsync(client, form, CancellationToken.None);

                    if (uint.TryParse(form["answeredUid"], out uint answered))
                    {
                        IMailFolder folder = await Mailbox.GetFolderAsync(client, form["answeredFolder"].ToString(), CancellationToken.None);
                        await folder.OpenAsync(FolderAccess.ReadWrite, CancellationToken.None);
                        await folder.AddFlagsAsync(new UniqueId(answered), MessageFlags.Answered, true, CancellationToken.None);
                    }
                }, CancellationToken.None);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                logger.LogWarning(error, "A message of {User} was sent, but the mailbox could not be updated.", session.User);
            }

            return new { saved };
        }).DisableAntiforgery();

        user.MapPost("/draft", async (HttpContext context, CancellationToken cancel) =>
        {
            IFormCollection form = await context.Request.ReadFormAsync(cancel);
            MailSession session = Session(context);
            MimeMessage message = await CreateMessageAsync(session, form, true, cancel);

            return await session.UseAsync(async client =>
            {
                IMailFolder drafts = await Mailbox.GetRoleFolderAsync(client, "drafts", cancel);
                UniqueId? uid = await drafts.AppendAsync(message, MessageFlags.Draft | MessageFlags.Seen, cancel);
                await RemoveDraftAsync(client, form, cancel);

                await drafts.OpenAsync(FolderAccess.ReadOnly, cancel);
                uid ??= (await drafts.FetchAsync(drafts.Count - 1, -1, MessageSummaryItems.UniqueId, cancel)).Last().UniqueId;

                // The files are taken from the draft the next time, and don't have to be sent again.
                AttachmentInfo[] attachments = Mailbox.ListAttachments(await Mailbox.GetSummaryAsync(drafts, uid.Value.Id, cancel));
                return new { folder = drafts.FullName, uid = uid.Value.Id, attachments };
            }, cancel);
        }).DisableAntiforgery();
    }

    private static UniqueId[] GetUids(uint[] uids) =>
        uids.Length > MaxUids ? throw new UserException(HttpStatusCode.BadRequest, "badRequest") : [.. uids.Where(uid => uid > 0).Select(uid => new UniqueId(uid))];

    private static async Task<IMailFolder> GetOwnFolderAsync(ImapClient client, string path, CancellationToken cancel)
    {
        IMailFolder folder = await Mailbox.GetFolderAsync(client, path, cancel);
        if (Mailbox.GetRole(folder).Length > 0 || ItemStore.IsItemFolder(folder))
            throw new UserException(HttpStatusCode.BadRequest, "folderInUse");
        return folder;
    }

    private static async Task RemoveDraftAsync(ImapClient client, IFormCollection form, CancellationToken cancel)
    {
        if (!uint.TryParse(form["draft"], out uint uid))
            return;

        IMailFolder drafts = await Mailbox.GetRoleFolderAsync(client, "drafts", cancel);
        await drafts.OpenAsync(FolderAccess.ReadWrite, cancel);
        await Mailbox.RemoveAsync(drafts, [new UniqueId(uid)], cancel);
    }

    private static async Task<MimeMessage> CreateMessageAsync(MailSession session, IFormCollection form, bool isDraft, CancellationToken cancel)
    {
        var attachments = new List<MimeEntity>();

        foreach (IFormFile file in form.Files)
        {
            var content = new MemoryStream();
            await file.CopyToAsync(content, cancel);
            content.Position = 0;

            if (!ContentType.TryParse(file.ContentType ?? "", out ContentType? type))
                type = new ContentType("application", "octet-stream");

            attachments.Add(new MimePart(type)
            {
                Content = new MimeContent(content),
                ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
                ContentTransferEncoding = ContentEncoding.Base64,
                FileName = Path.GetFileName(file.FileName)
            });
        }

        // Attachments of a message which is forwarded, or of a draft: folder, UID and parts.
        if (uint.TryParse(form["sourceUid"], out uint uid) && form["sourceParts"].Count > 0)
        {
            attachments.AddRange(await session.UseAsync(async client =>
            {
                IMailFolder folder = await Mailbox.GetFolderAsync(client, form["sourceFolder"].ToString(), cancel);
                await folder.OpenAsync(FolderAccess.ReadOnly, cancel);
                var parts = new List<MimeEntity>();
                foreach (string? part in form["sourceParts"])
                {
                    if (!string.IsNullOrEmpty(part))
                        parts.Add(await ((ImapFolder)folder).GetBodyPartAsync(new UniqueId(uid), part, cancel));
                }
                return parts;
            }, cancel));
        }

        return Mailbox.CreateMessage(session, form["name"], form["to"].ToString(), form["cc"].ToString(), form["bcc"].ToString(), form["subject"].ToString(),
            form["html"].ToString(), form["inReplyTo"], attachments, isDraft);
    }

    private static void MapItems(RouteGroupBuilder user)
    {
        user.MapGet("/events", (DateTimeOffset from, DateTimeOffset to, HttpContext context, CancellationToken cancel) =>
            ItemService.GetOccurrencesAsync(Session(context), from.UtcDateTime, to.UtcDateTime, cancel));

        user.MapGet("/event", (string id, HttpContext context, CancellationToken cancel) => ItemService.GetEventAsync(Session(context), id, cancel));

        user.MapPost("/event", async (EventRequest request, HttpContext context, CancellationToken cancel) =>
            new { id = (await ItemService.SaveEventAsync(Session(context), request.Id, request.Event, request.Notify, cancel)).Id });

        user.MapPost("/event/delete", (EventRequest request, HttpContext context, CancellationToken cancel) =>
            ItemService.DeleteEventAsync(Session(context), request.Id ?? "", request.Occurrence, request.Notify, cancel));

        user.MapPost("/event/answer", async (AnswerRequest request, HttpContext context, CancellationToken cancel) =>
        {
            MailSession session = Session(context);
            Invitation? invitation = await session.UseAsync(async client => (await Mailbox.ReadMessageAsync(session, client, request.Folder, request.Uid, cancel)).Invitation, cancel);
            await ItemService.AnswerAsync(session, invitation ?? throw new UserException(HttpStatusCode.NotFound, "eventNotFound"), request.Status, true, cancel);
        });

        user.MapGet("/contacts", async (HttpContext context, CancellationToken cancel) =>
            (await ItemService.GetContactsAsync(Session(context), cancel)).Select(pair => pair.Data).OrderBy(contact => contact.DisplayName, StringComparer.CurrentCultureIgnoreCase));

        user.MapPost("/contacts", async (ContactData contact, HttpContext context, CancellationToken cancel) =>
            new { id = (await ItemService.SaveContactAsync(Session(context), contact, cancel)).Id });

        user.MapPost("/contacts/delete", (ContactData contact, HttpContext context, CancellationToken cancel) =>
            ItemService.DeleteContactAsync(Session(context), contact.Id, cancel));
    }

    private static void MapAdministration(RouteGroupBuilder user)
    {
        user.MapGet("/settings", (HttpContext context, AdminService admin) => admin.GetUserSettings(Session(context)));
        user.MapPost("/settings", (UserSettings settings, HttpContext context, AdminService admin) => admin.SaveUserSettings(Session(context), settings));

        user.MapPost("/password", async (PasswordRequest request, HttpContext context, AdminService admin, SessionStore store) =>
        {
            MailSession session = Session(context);
            admin.ChangePassword(session, request.Current, request.New);
            await store.LogoffUserAsync(session.User);
        });

        RouteGroupBuilder group = user.MapGroup("/admin");

        group.MapGet("/status", (HttpContext context, AdminService admin) => admin.GetStatus(Session(context)));
        group.MapGet("/queue", (HttpContext context, AdminService admin) => admin.GetQueue(Session(context)));
        group.MapPost("/queue", (QueueRequest request, HttpContext context, AdminService admin) => admin.ChangeQueue(Session(context), request.Id, request.Remove));

        group.MapGet("/domains", (HttpContext context, AdminService admin) => admin.GetDomains(Session(context)));
        group.MapPost("/domains", (DomainInfo data, HttpContext context, AdminService admin) => admin.SaveDomain(Session(context), data));
        group.MapDelete("/domains/{id:int}", (int id, HttpContext context, AdminService admin) => admin.DeleteDomain(Session(context), id));

        group.MapGet("/domains/{domain:int}/accounts", (int domain, HttpContext context, AdminService admin) => admin.GetAccounts(Session(context), domain));
        group.MapPost("/domains/{domain:int}/accounts", (int domain, AccountInfo data, HttpContext context, AdminService admin) => admin.SaveAccount(Session(context), domain, data));
        group.MapDelete("/domains/{domain:int}/accounts/{id:int}", (int domain, int id, HttpContext context, AdminService admin) => admin.DeleteAccount(Session(context), domain, id));

        group.MapGet("/domains/{domain:int}/aliases", (int domain, HttpContext context, AdminService admin) => admin.GetAliases(Session(context), domain));
        group.MapPost("/domains/{domain:int}/aliases", (int domain, AliasInfo data, HttpContext context, AdminService admin) => admin.SaveAlias(Session(context), domain, data));
        group.MapDelete("/domains/{domain:int}/aliases/{id:int}", (int domain, int id, HttpContext context, AdminService admin) => admin.DeleteAlias(Session(context), domain, id));

        group.MapGet("/domains/{domain:int}/lists", (int domain, HttpContext context, AdminService admin) => admin.GetLists(Session(context), domain));
        group.MapPost("/domains/{domain:int}/lists", (int domain, ListInfo data, HttpContext context, AdminService admin) => admin.SaveList(Session(context), domain, data));
        group.MapDelete("/domains/{domain:int}/lists/{id:int}", (int domain, int id, HttpContext context, AdminService admin) => admin.DeleteList(Session(context), domain, id));
    }
}
