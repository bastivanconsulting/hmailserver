// Copyright (c) 2026 Bastivan Consulting SAS.

using MailKit.Security;

namespace hMailServer.Web;

/// <summary>The section hMail in appsettings.json.</summary>
public sealed class WebOptions
{
    public string ImapHost { get; set; } = "127.0.0.1";
    public int ImapPort { get; set; } = 143;
    public string SmtpHost { get; set; } = "127.0.0.1";
    public int SmtpPort { get; set; } = 587;

    /// <summary>Auto uses STARTTLS when the server offers it. Ssl and None can be chosen instead.</summary>
    public string Security { get; set; } = "Auto";

    public bool EnableActiveSync { get; set; }
    public bool EnableAdministration { get; set; } = true;

    /// <summary>The web interface is meant for Windows Server. Only for development.</summary>
    public bool AllowWorkstation { get; set; }

    /// <summary>The state of the mobile devices.</summary>
    public string DataDirectory { get; set; } = ServiceSetup.DefaultDirectory;

    public int SessionMinutes { get; set; } = 60;
    public int MaxMessageMegabytes { get; set; } = 25;

    /// <summary>Addresses of reverse proxies which may tell the address of the client.</summary>
    public string[] TrustedProxies { get; set; } = [];

    public SecureSocketOptions SocketOptions => Security.ToLowerInvariant() switch
    {
        "none" => SecureSocketOptions.None,
        "ssl" => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTlsWhenAvailable
    };
}
