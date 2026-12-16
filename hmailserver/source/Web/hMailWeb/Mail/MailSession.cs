// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Net.Security;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace hMailServer.Web.Mail;

/// <summary>
/// A user who is logged on, with one connection to the IMAP server. The password is only kept in
/// memory: it's needed for SMTP, and when the connection has to be made again.
/// </summary>
public sealed class MailSession(WebOptions options, string user, string password) : IAsyncDisposable
{
    // The password is checked again this often, since it may have been changed, or the account disabled.
    private static readonly TimeSpan MaxConnectionAge = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, object> _caches = [];
    private ImapClient? _client;
    private DateTime _connected;

    public string User { get; } = user;
    public string Domain => User[(User.IndexOf('@') + 1)..];
    public DateTime LastUsed { get; private set; } = DateTime.UtcNow;

    /// <summary>The password is not valid any more.</summary>
    public bool IsRevoked { get; private set; }

    /// <summary>Set for the administrator of the server, who has no mailbox.</summary>
    public bool IsServerAdministrator { get; init; }

    internal string Password => password;

    public void Touch() => LastUsed = DateTime.UtcNow;

    /// <summary>Runs the action with the connection, which is only used by one request at a time.</summary>
    public async Task<T> UseAsync<T>(Func<ImapClient, Task<T>> action, CancellationToken cancel)
    {
        if (IsServerAdministrator)
            throw new UserException(HttpStatusCode.Forbidden, "noMailbox");

        await _lock.WaitAsync(cancel);

        try
        {
            for (int attempt = 0; ; attempt++)
            {
                ImapClient client = await ConnectAsync(cancel);

                try
                {
                    return await action(client);
                }
                catch (Exception error) when (attempt == 0 && error is IOException or ServiceNotConnectedException or ImapProtocolException)
                {
                    // The server was restarted, or has closed a connection which was not used.
                    Disconnect();
                }
                catch (OperationCanceledException)
                {
                    // The answer may still be on its way, so the connection can't be used again.
                    Disconnect();
                    throw;
                }
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task UseAsync(Func<ImapClient, Task> action, CancellationToken cancel) =>
        UseAsync(async client => { await action(client); return true; }, cancel);

    /// <summary>Only to be used while the connection is used.</summary>
    internal T GetCache<T>(string name, Func<T> create) where T : class
    {
        if (!_caches.TryGetValue(name, out object? cache))
            _caches[name] = cache = create();
        return (T)cache;
    }

    private async Task<ImapClient> ConnectAsync(CancellationToken cancel)
    {
        if (_client is { IsConnected: true, IsAuthenticated: true } && DateTime.UtcNow - _connected < MaxConnectionAge)
            return _client;

        Disconnect();

        var client = new ImapClient { Timeout = 60_000 };
        try
        {
            AcceptLocalCertificate(client, options.ImapHost);
            await client.ConnectAsync(options.ImapHost, options.ImapPort, options.SocketOptions, cancel);
            await client.AuthenticateAsync(User, password, cancel);
        }
        catch (Exception error)
        {
            IsRevoked |= error is AuthenticationException;
            client.Dispose();
            throw;
        }

        _connected = DateTime.UtcNow;
        return _client = client;
    }

    public async Task SendAsync(MimeMessage message, CancellationToken cancel)
    {
        using var client = new SmtpClient { Timeout = 120_000 };
        AcceptLocalCertificate(client, options.SmtpHost);

        await client.ConnectAsync(options.SmtpHost, options.SmtpPort, options.SocketOptions, cancel);
        await client.AuthenticateAsync(User, password, cancel);
        await client.SendAsync(message, cancel);
        await client.DisconnectAsync(true, cancel);
    }

    /// <summary>
    /// The certificate is made for the name on Internet, and not for 127.0.0.1. Nobody can listen
    /// to a connection within the computer, so it's only verified for other servers.
    /// </summary>
    private static void AcceptLocalCertificate(IMailService client, string host)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || (IPAddress.TryParse(host, out IPAddress? address) && IPAddress.IsLoopback(address)))
            client.ServerCertificateValidationCallback = (_, _, _, _) => true;
    }

    private void Disconnect()
    {
        _client?.Dispose();
        _client = null;
    }

    public async ValueTask DisposeAsync()
    {
        await _lock.WaitAsync();
        Disconnect();
        _lock.Release();
    }
}

/// <summary>An error which is shown to the user. The text is translated in the browser.</summary>
public sealed class UserException(HttpStatusCode status, string code) : Exception(code)
{
    public HttpStatusCode Status { get; } = status;
}
