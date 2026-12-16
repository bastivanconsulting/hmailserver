// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Net.Sockets;
using hMailServer.Web;
using hMailServer.Web.ActiveSync;
using hMailServer.Web.Admin;
using hMailServer.Web.Mail;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;

if (args is ["/install" or "/uninstall", ..])
{
    try
    {
        if (!WindowsEdition.IsServer())
            throw new PlatformNotSupportedException("The web interface of hMail V2 requires Windows Server.");

        return args[0] == "/uninstall" ? ServiceSetup.Uninstall() : ServiceSetup.Install(args.Length > 1 ? int.Parse(args[1]) : 443);
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

// The settings and wwwroot are beside the program, also when Windows starts the service in System32.
WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

// Kept when the program is updated.
builder.Configuration.AddJsonFile(Path.Combine(ServiceSetup.DefaultDirectory, "appsettings.json"), optional: true, reloadOnChange: true);
builder.Configuration.AddCommandLine(args);

builder.Services.AddHostedService<WindowsService>();

var options = new WebOptions();
builder.Configuration.GetSection("hMail").Bind(options);

if (!options.AllowWorkstation && !WindowsEdition.IsServer())
{
    Console.Error.WriteLine("The web interface of hMail V2 requires Windows Server.");
    return 1;
}

builder.Services.AddSingleton(options);
builder.Services.AddSingleton<LogonThrottle>();
builder.Services.AddSingleton<AdminService>();
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddHostedService(services => services.GetRequiredService<SessionStore>());
builder.Services.AddSingleton<DeviceStore>();
builder.Services.AddResponseCompression();

long maxSize = options.MaxMessageMegabytes * 1024L * 1024 + 1024 * 1024;
builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Limits.MaxRequestBodySize = maxSize;
});
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(form =>
{
    form.MultipartBodyLengthLimit = maxSize;
    form.ValueLengthLimit = 10 * 1024 * 1024;
});

WebApplication app = builder.Build();

if (options.TrustedProxies.Length > 0)
{
    var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    foreach (string proxy in options.TrustedProxies)
        forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
    app.UseForwardedHeaders(forwarded);
}

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    Exception? error = context.Features.Get<IExceptionHandlerFeature>()?.Error;

    (HttpStatusCode status, string code) = error switch
    {
        UserException known => (known.Status, known.Message),
        AuthenticationException => (HttpStatusCode.Unauthorized, "loggedOff"),
        BadHttpRequestException { StatusCode: 413 } => (HttpStatusCode.RequestEntityTooLarge, "tooLarge"),
        BadHttpRequestException => (HttpStatusCode.BadRequest, "badRequest"),
        SmtpCommandException smtp => (HttpStatusCode.BadRequest, "server:" + smtp.Message),
        ImapCommandException imap => (HttpStatusCode.BadRequest, "server:" + (imap.ResponseText ?? imap.Message)),
        SocketException or IOException or ServiceNotConnectedException or SslHandshakeException => (HttpStatusCode.ServiceUnavailable, "noServer"),
        _ => (HttpStatusCode.InternalServerError, "unknown")
    };

    if (status >= HttpStatusCode.InternalServerError)
        context.RequestServices.GetRequiredService<ILogger<Program>>().LogError(error, "The request {Path} failed.", context.Request.Path);

    context.Response.StatusCode = (int)status;
    await context.Response.WriteAsJsonAsync(new { error = code });
}));

app.Use(async (context, next) =>
{
    IHeaderDictionary headers = context.Response.Headers;
    // Style attributes are needed by the messages which are quoted. They can't load anything.
    headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self'; style-src-attr 'unsafe-inline'; script-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'self'";
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Cross-Origin-Opener-Policy"] = "same-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (context.Request.IsHttps)
        headers.StrictTransportSecurity = "max-age=31536000";

    if (context.Request.Path.StartsWithSegments("/api"))
    {
        headers.CacheControl = "no-store";

        // Together with the cookie, which is only sent by pages of this site, this keeps other
        // sites from doing anything in the name of the user: they can't add this header.
        if (!HttpMethods.IsGet(context.Request.Method) && context.Request.Headers["X-hMail"] != "1")
        {
            context.Response.StatusCode = 400;
            return;
        }
    }

    await next();
});

app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache" });

Api.Map(app, options);

if (options.EnableActiveSync)
    ActiveSyncEndpoint.Map(app);

app.Run();
return 0;
