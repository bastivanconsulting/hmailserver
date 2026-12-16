// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Text;
using System.Xml.Linq;
using hMailServer.Web.Mail;
using MailKit.Security;

namespace hMailServer.Web.ActiveSync;

/// <summary>
/// The address mobile devices use, described in MS-ASHTTP. Microsoft offers a patent license for
/// servers with this protocol, so it's turned off until the administrator has decided to use it.
/// </summary>
public static class ActiveSyncEndpoint
{
    private const string Path = "/Microsoft-Server-ActiveSync";
    private const string ContentType = "application/vnd.ms-sync.wbxml";

    private static readonly Dictionary<int, string> Commands = new()
    {
        [0] = "Sync", [1] = "SendMail", [2] = "SmartForward", [3] = "SmartReply", [4] = "GetAttachment", [9] = "FolderSync", [10] = "FolderCreate", [11] = "FolderDelete",
        [12] = "FolderUpdate", [13] = "MoveItems", [14] = "GetItemEstimate", [15] = "MeetingResponse", [16] = "Search", [17] = "Settings", [18] = "Ping",
        [19] = "ItemOperations", [20] = "Provision", [21] = "ResolveRecipients", [22] = "ValidateCert"
    };

    private static readonly string[] Supported =
    [
        "Sync", "SendMail", "SmartForward", "SmartReply", "FolderSync", "FolderCreate", "FolderDelete", "FolderUpdate", "MoveItems", "GetItemEstimate",
        "MeetingResponse", "Search", "Settings", "Ping", "ItemOperations", "Provision", "ResolveRecipients"
    ];

    public static void Map(WebApplication app)
    {
        app.MapMethods(Path, ["OPTIONS", "POST"], HandleAsync);
    }

    private static async Task HandleAsync(HttpContext context, SessionStore sessions, DeviceStore devices, ILogger<DeviceStore> logger)
    {
        HttpResponse response = context.Response;
        response.Headers["MS-Server-ActiveSync"] = "14.3";
        response.Headers.CacheControl = "private";

        // A password must never be sent over Internet without encryption.
        bool local = context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote);
        if (!context.Request.IsHttps && !local)
        {
            response.StatusCode = 403;
            return;
        }

        if (ReadCredentials(context.Request) is not (string user, string password))
        {
            response.StatusCode = 401;
            response.Headers.WWWAuthenticate = "Basic realm=\"hMail V2\", charset=\"UTF-8\"";
            return;
        }

        (string command, string device, string type) = ReadQuery(context.Request);

        MailSession session;
        try
        {
            session = await sessions.GetDeviceSessionAsync(user, password, device, Api.GetAddress(context), context.RequestAborted);
        }
        catch (UserException error)
        {
            response.StatusCode = error.Status == HttpStatusCode.Unauthorized ? 401 : 503;
            if (error.Status == HttpStatusCode.Unauthorized)
                response.Headers.WWWAuthenticate = "Basic realm=\"hMail V2\", charset=\"UTF-8\"";
            else
                response.Headers.RetryAfter = "900";
            return;
        }

        if (session.IsServerAdministrator)
        {
            response.StatusCode = 403;
            return;
        }

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.Headers["MS-ASProtocolVersions"] = "14.0,14.1";
            response.Headers["MS-ASProtocolCommands"] = string.Join(',', Supported);
            return;
        }

        if (device.Length is 0 or > 200 || !Supported.Contains(command))
        {
            response.StatusCode = device.Length is 0 or > 200 ? 400 : 501;
            return;
        }

        try
        {
            using var body = new MemoryStream();
            await context.Request.Body.CopyToAsync(body, context.RequestAborted);
            XElement? request = body.Length == 0 ? null : Wbxml.Decode(body.GetBuffer().AsSpan(0, (int)body.Length));

            DeviceState state = devices.Get(session.User, device, type);
            XElement? answer = await new CommandHandler(session, state, devices, logger).RunAsync(command, request, context.RequestAborted);

            response.ContentType = ContentType;
            if (answer != null)
                await response.Body.WriteAsync(Wbxml.Encode(answer), context.RequestAborted);
        }
        catch (InvalidDataException error)
        {
            logger.LogWarning("A device sent an invalid request. {Message}", error.Message);
            response.StatusCode = 400;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The device has given up, which it does all the time with Ping.
        }
        catch (AuthenticationException)
        {
            // The password was changed.
            response.StatusCode = 401;
        }
        catch (Exception error)
        {
            logger.LogError(error, "The command {Command} of a device failed.", command);
            response.StatusCode = 500;
        }
    }

    private static (string User, string Password)? ReadCredentials(HttpRequest request)
    {
        string header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            return null;

        string text;
        try
        {
            text = Encoding.UTF8.GetString(Convert.FromBase64String(header[6..].Trim()));
        }
        catch (FormatException)
        {
            return null;
        }

        int colon = text.IndexOf(':');
        if (colon <= 0)
            return null;

        // Some devices put a Windows domain before the name.
        string user = text[..colon];
        user = user[(user.LastIndexOf('\\') + 1)..];
        return user.Contains('@') ? (user, text[(colon + 1)..]) : null;
    }

    /// <summary>The parameters are written out, or packed in base64.</summary>
    private static (string Command, string Device, string Type) ReadQuery(HttpRequest request)
    {
        if (request.Query.TryGetValue("Cmd", out var command))
            return (command.ToString(), request.Query["DeviceId"].ToString(), request.Query["DeviceType"].ToString());

        try
        {
            byte[] data = Convert.FromBase64String(Uri.UnescapeDataString(request.QueryString.Value?.TrimStart('?') ?? ""));
            int position = 4;

            byte[] Next()
            {
                int length = data[position++];
                position += length;
                return data[(position - length)..position];
            }

            string device = Convert.ToHexString(Next());
            Next();
            string type = Encoding.ASCII.GetString(Next());
            return (Commands.GetValueOrDefault(data[1], ""), device, type);
        }
        catch (Exception error) when (error is FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            return ("", "", "");
        }
    }
}
