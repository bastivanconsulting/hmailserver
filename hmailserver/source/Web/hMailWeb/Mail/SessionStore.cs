// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using hMailServer.Web.Admin;
using MailKit.Security;

namespace hMailServer.Web.Mail;

/// <summary>
/// The users who are logged on. The browser only gets a random number. Everyone has to log on
/// again when the service is restarted, since no passwords are written to disk.
/// </summary>
public sealed class SessionStore(WebOptions options, LogonThrottle throttle, AdminService admin, ILogger<SessionStore> logger) : BackgroundService
{
    public const string CookieName = "hmail";

    private readonly ConcurrentDictionary<string, MailSession> _sessions = new();

    public async Task<(string Id, MailSession Session)> LogonAsync(string user, string password, string address, CancellationToken cancel)
    {
        MailSession session = await AuthenticateAsync(user, password, address, cancel);

        string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _sessions[Hash(id)] = session;
        return (id, session);
    }

    /// <summary>For ActiveSync, where every request contains the password.</summary>
    public async Task<MailSession> GetDeviceSessionAsync(string user, string password, string device, string address, CancellationToken cancel)
    {
        string key = "device:" + Hash(user + "\n" + password + "\n" + device);

        if (_sessions.TryGetValue(key, out MailSession? session))
        {
            if (!session.IsRevoked)
            {
                session.Touch();
                return session;
            }

            if (_sessions.TryRemove(new KeyValuePair<string, MailSession>(key, session)))
                await session.DisposeAsync();
        }

        session = await AuthenticateAsync(user, password, address, cancel);

        MailSession winner = _sessions.GetOrAdd(key, session);
        if (winner != session)
            await session.DisposeAsync();

        return winner;
    }

    private async Task<MailSession> AuthenticateAsync(string user, string password, string address, CancellationToken cancel)
    {
        user = user.Trim();
        throttle.Reserve(address, user);
        bool failed = false;

        try
        {
            if (!user.Contains('@'))
            {
                if (!options.EnableAdministration || !admin.IsServerAdministrator(user, password))
                    throw new AuthenticationException();

                throttle.OnSuccess(user);
                return new MailSession(options, user, password) { IsServerAdministrator = true };
            }

            var session = new MailSession(options, user.ToLowerInvariant(), password);
            await session.UseAsync(_ => Task.FromResult(true), cancel);
            throttle.OnSuccess(user);
            return session;
        }
        catch (AuthenticationException)
        {
            failed = true;
            logger.LogWarning("Logon failed for {User} from {Address}.", user.ReplaceLineEndings(""), address);
            throw new UserException(HttpStatusCode.Unauthorized, "badLogon");
        }
        finally
        {
            // The password was right, or the mail server did not answer.
            if (!failed)
                throttle.Release(address, user);
        }
    }

    public MailSession? Find(string? id) =>
        id is { Length: 64 } && _sessions.TryGetValue(Hash(id), out MailSession? session) && !IsExpired(session) && !session.IsRevoked ? session : null;

    public async Task LogoffAsync(string? id)
    {
        if (id != null && _sessions.TryRemove(Hash(id), out MailSession? session))
            await session.DisposeAsync();
    }

    /// <summary>All browsers and devices, after the password was changed.</summary>
    public async Task LogoffUserAsync(string user)
    {
        foreach ((string key, MailSession session) in _sessions)
        {
            if (session.User.Equals(user, StringComparison.OrdinalIgnoreCase) && _sessions.TryRemove(key, out _))
                await session.DisposeAsync();
        }
    }

    private bool IsExpired(MailSession session) => DateTime.UtcNow - session.LastUsed > TimeSpan.FromMinutes(options.SessionMinutes);

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        while (await timer.WaitForNextTickAsync(stop))
        {
            foreach ((string key, MailSession session) in _sessions)
            {
                if ((IsExpired(session) || session.IsRevoked) && _sessions.TryRemove(key, out _))
                    await session.DisposeAsync();
            }

            throttle.Clean();
        }
    }
}

/// <summary>
/// Slows down the guessing of passwords. The mail server only sees the address of this service,
/// so its own auto-ban can't do it.
/// </summary>
public sealed class LogonThrottle
{
    private const int MaxPerAddress = 10;
    private const int MaxPerUser = 20;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, (int Count, DateTime First)> _failures = new();

    /// <summary>
    /// Counts the attempt before the password is checked. Otherwise many attempts at the same time
    /// would all be allowed.
    /// </summary>
    public void Reserve(string address, string user)
    {
        int byAddress = Add("a:" + GetNetwork(address)), byUser = Add("u:" + user.ToLowerInvariant());
        if (byAddress > MaxPerAddress || byUser > MaxPerUser)
            throw new UserException(HttpStatusCode.TooManyRequests, "tooManyLogons");
    }

    public void Release(string address, string user)
    {
        Remove("a:" + GetNetwork(address));
        Remove("u:" + user.ToLowerInvariant());
    }

    public void OnSuccess(string user)
    {
        // The address is not cleared: someone with one account could otherwise go on guessing.
        _failures.TryRemove("u:" + user.ToLowerInvariant(), out _);
    }

    public void Clean()
    {
        foreach ((string key, (int _, DateTime first)) in _failures)
        {
            if (DateTime.UtcNow - first > Window)
                _failures.TryRemove(key, out _);
        }
    }

    private void Remove(string key)
    {
        while (_failures.TryGetValue(key, out (int Count, DateTime First) value) && !_failures.TryUpdate(key, (Math.Max(0, value.Count - 1), value.First), value))
        {
        }
    }

    private int Add(string key) => _failures.AddOrUpdate(key, (1, DateTime.UtcNow),
        (_, value) => DateTime.UtcNow - value.First > Window ? (1, DateTime.UtcNow) : (value.Count + 1, value.First)).Count;

    /// <summary>An IPv6 user has a whole network, and could change the address for every attempt.</summary>
    private static string GetNetwork(string text)
    {
        if (!IPAddress.TryParse(text, out IPAddress? address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6 || address.IsIPv4MappedToIPv6)
            return text;

        return Convert.ToHexString(address.GetAddressBytes(), 0, 8);
    }
}
