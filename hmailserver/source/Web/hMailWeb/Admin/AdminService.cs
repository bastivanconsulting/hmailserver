// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Net;
using System.Runtime.InteropServices;
using hMailServer.Web.Mail;

namespace hMailServer.Web.Admin;

public sealed record ServerStatusInfo(string Version, string State, string Started, int Processed, int Viruses, int Spam, int Smtp, int Pop3, int Imap, int Queue);

public sealed record DomainInfo(int Id, string Name, bool Active, string Postmaster, int MaxSize, int Accounts, int Aliases, int Lists);

public sealed record AccountInfo(int Id, string Address, bool Active, string FirstName, string LastName, int MaxSize, double Size, int AdminLevel, string? Password);

public sealed record AliasInfo(int Id, string Name, string Value, bool Active);

public sealed record ListInfo(int Id, string Address, bool Active, int Mode, bool RequireAuthentication, string[] Members);

public sealed record QueueItem(string Id, string Created, string From, string To, string NextTry, string Tries);

public sealed record UserSettings(bool VacationOn, string VacationSubject, string VacationMessage, bool ForwardOn, string ForwardAddress, bool ForwardKeep,
    bool SignatureOn, string SignatureHtml, string FirstName, string LastName, int QuotaUsed, int AdminLevel);

/// <summary>
/// Uses the COM API of hMail V2 with the name and password of the user, so that the server itself
/// decides what the user may do: nothing but the own account, one domain, or everything.
/// </summary>
public sealed class AdminService(ILogger<AdminService> logger)
{
    private const string ProgId = "hMailServer.Application";

    private static dynamic? Open(string user, string password)
    {
        if (!OperatingSystem.IsWindows() || Type.GetTypeFromProgID(ProgId) is not { } type)
            throw new COMException("The COM API is not registered.");

        // Everyone would be an administrator as long as no password has been chosen.
        if (password.Length == 0)
            return null;

        dynamic application = Activator.CreateInstance(type)!;
        return application.Authenticate(user, password) == null ? null : application;
    }

    public bool IsServerAdministrator(string user, string password)
    {
        if (!user.Equals("administrator", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            return Open(user, password) != null;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException)
        {
            logger.LogError(error, "The COM API of hMail V2 can not be used.");
            throw new UserException(HttpStatusCode.ServiceUnavailable, "noAdministration");
        }
    }

    private T Use<T>(MailSession session, Func<dynamic, T> action)
    {
        try
        {
            dynamic application = Open(session.User, session.Password) ?? throw new UserException(HttpStatusCode.Forbidden, "noPermission");
            return action(application);
        }
        catch (UnauthorizedAccessException error)
        {
            logger.LogError(error, "The COM API of hMail V2 can not be used.");
            throw new UserException(HttpStatusCode.ServiceUnavailable, "noAdministration");
        }
        catch (COMException error)
        {
            logger.LogWarning("COM: {Message}", error.Message);

            // The server answers with this text if the user lacks the permission.
            if (error.Message.Contains("access", StringComparison.OrdinalIgnoreCase) && error.Message.Contains("denied", StringComparison.OrdinalIgnoreCase))
                throw new UserException(HttpStatusCode.Forbidden, "noPermission");

            // Other messages tell what's wrong with a value, such as an address which is in use.
            throw new UserException(HttpStatusCode.BadRequest, error.HResult == unchecked((int)0x80040154) ? "noAdministration" : "server:" + error.Message);
        }
    }

    private static List<T> Read<T>(dynamic collection, Func<dynamic, T> read)
    {
        var items = new List<T>();
        int count = collection.Count;
        for (int i = 0; i < count; i++)
            items.Add(read(collection.Item[i]));
        return items;
    }

    public ServerStatusInfo GetStatus(MailSession session) => Use(session, application =>
    {
        dynamic status = application.Status;
        string state = (int)application.ServerState switch { 1 => "stopped", 2 => "starting", 3 => "running", 4 => "stopping", _ => "unknown" };
        string queue = status.UndeliveredMessages ?? "";

        return new ServerStatusInfo((string)application.Version, state, (string)status.StartTime, (int)status.ProcessedMessages, (int)status.RemovedViruses,
            (int)status.RemovedSpamMessages, (int)status.SessionCount[1], (int)status.SessionCount[3], (int)status.SessionCount[5],
            queue.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length);
    });

    public QueueItem[] GetQueue(MailSession session) => Use(session, application =>
    {
        // One line per message: ID, created, from, to, next try, file name, locked and number of tries.
        string text = application.Status.UndeliveredMessages ?? "";
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => line.Split('\t')).Where(parts => parts.Length >= 8)
            .Select(parts => new QueueItem(parts[0], parts[1], parts[2], parts[3], parts[4], parts[7])).Take(500).ToArray();
    });

    public void ChangeQueue(MailSession session, long id, bool remove) => Use(session, application =>
    {
        dynamic queue = application.GlobalObjects.DeliveryQueue;
        if (remove)
            queue.Remove(id);
        else
        {
            queue.ResetDeliveryTime(id);
            queue.StartDelivery();
        }
        return true;
    });

    public DomainInfo[] GetDomains(MailSession session) => Use(session, application => Read<DomainInfo>(application.Domains, (Func<dynamic, DomainInfo>)ReadDomain).ToArray());

    private static DomainInfo ReadDomain(dynamic domain) => new((int)domain.ID, (string)domain.Name, (bool)domain.Active, (string)domain.Postmaster, (int)domain.MaxSize,
        (int)domain.Accounts.Count, (int)domain.Aliases.Count, (int)domain.DistributionLists.Count);

    public DomainInfo SaveDomain(MailSession session, DomainInfo data) => Use(session, application =>
    {
        dynamic domain = data.Id == 0 ? application.Domains.Add() : application.Domains.ItemByDBID[data.Id];
        domain.Name = data.Name.Trim().ToLowerInvariant();
        domain.Active = data.Active;
        domain.Postmaster = data.Postmaster;
        domain.MaxSize = data.MaxSize;
        domain.Save();
        return (DomainInfo)ReadDomain(domain);
    });

    public void DeleteDomain(MailSession session, int id) => Use(session, application => { application.Domains.ItemByDBID[id].Delete(); return true; });

    private static dynamic GetDomain(dynamic application, int id) => application.Domains.ItemByDBID[id];

    public AccountInfo[] GetAccounts(MailSession session, int domain) => Use(session, application =>
        Read<AccountInfo>(GetDomain(application, domain).Accounts, (Func<dynamic, AccountInfo>)ReadAccount).ToArray());

    private static AccountInfo ReadAccount(dynamic account) => new((int)account.ID, (string)account.Address, (bool)account.Active, (string)account.PersonFirstName,
        (string)account.PersonLastName, (int)account.MaxSize, (double)account.Size, (int)account.AdminLevel, null);

    public AccountInfo SaveAccount(MailSession session, int domain, AccountInfo data) => Use(session, application =>
    {
        bool isNew = data.Id == 0;
        if (isNew && string.IsNullOrEmpty(data.Password))
            throw new UserException(HttpStatusCode.BadRequest, "passwordRequired");

        if (!string.IsNullOrEmpty(data.Password) && !(bool)application.Utilities.IsStrongPassword(data.Address, data.Password))
            throw new UserException(HttpStatusCode.BadRequest, "weakPassword");

        dynamic accounts = GetDomain(application, domain).Accounts;
        dynamic account = isNew ? accounts.Add() : accounts.ItemByDBID[data.Id];
        account.Address = data.Address.Trim().ToLowerInvariant();
        account.Active = data.Active;
        account.PersonFirstName = data.FirstName;
        account.PersonLastName = data.LastName;
        account.MaxSize = data.MaxSize;
        if (!string.IsNullOrEmpty(data.Password))
            account.Password = data.Password;
        if ((int)account.AdminLevel != data.AdminLevel)
            account.AdminLevel = data.AdminLevel;
        account.Save();
        return (AccountInfo)ReadAccount(account);
    });

    public void DeleteAccount(MailSession session, int domain, int id) => Use(session, application => { GetDomain(application, domain).Accounts.ItemByDBID[id].Delete(); return true; });

    public AliasInfo[] GetAliases(MailSession session, int domain) => Use(session, application =>
        Read<AliasInfo>(GetDomain(application, domain).Aliases, (Func<dynamic, AliasInfo>)ReadAlias).ToArray());

    private static AliasInfo ReadAlias(dynamic alias) => new((int)alias.ID, (string)alias.Name, (string)alias.Value, (bool)alias.Active);

    public AliasInfo SaveAlias(MailSession session, int domain, AliasInfo data) => Use(session, application =>
    {
        dynamic aliases = GetDomain(application, domain).Aliases;
        dynamic alias = data.Id == 0 ? aliases.Add() : aliases.ItemByDBID[data.Id];
        alias.Name = data.Name.Trim().ToLowerInvariant();
        alias.Value = data.Value.Trim();
        alias.Active = data.Active;
        alias.Save();
        return (AliasInfo)ReadAlias(alias);
    });

    public void DeleteAlias(MailSession session, int domain, int id) => Use(session, application => { GetDomain(application, domain).Aliases.DeleteByDBID(id); return true; });

    public ListInfo[] GetLists(MailSession session, int domain) => Use(session, application =>
        Read<ListInfo>(GetDomain(application, domain).DistributionLists, (Func<dynamic, ListInfo>)ReadList).ToArray());

    private static ListInfo ReadList(dynamic list) => new((int)list.ID, (string)list.Address, (bool)list.Active, (int)list.Mode, (bool)list.RequireSMTPAuth,
        Read<string>(list.Recipients, (Func<dynamic, string>)(recipient => (string)recipient.RecipientAddress)).ToArray());

    public ListInfo SaveList(MailSession session, int domain, ListInfo data) => Use(session, application =>
    {
        dynamic lists = GetDomain(application, domain).DistributionLists;
        dynamic list = data.Id == 0 ? lists.Add() : lists.ItemByDBID[data.Id];
        list.Address = data.Address.Trim().ToLowerInvariant();
        list.Active = data.Active;
        list.Mode = data.Mode;
        list.RequireSMTPAuth = data.RequireAuthentication;
        list.Save();

        var wanted = data.Members.Select(member => member.Trim()).Where(member => member.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        dynamic recipients = list.Recipients;

        List<(int Id, string Address)> existing = Read<(int, string)>(recipients, (Func<dynamic, (int, string)>)(recipient => ((int)recipient.ID, (string)recipient.RecipientAddress)));
        foreach ((int id, string address) in existing)
        {
            if (!wanted.Remove(address))
                recipients.DeleteByDBID(id);
        }

        foreach (string address in wanted)
        {
            dynamic recipient = recipients.Add();
            recipient.RecipientAddress = address;
            recipient.Save();
        }

        return (ListInfo)ReadList(lists.ItemByDBID[(int)list.ID]);
    });

    public void DeleteList(MailSession session, int domain, int id) => Use(session, application => { GetDomain(application, domain).DistributionLists.DeleteByDBID(id); return true; });

    private static dynamic GetOwnAccount(MailSession session, dynamic application) => application.Authenticate(session.User, session.Password);

    public UserSettings GetUserSettings(MailSession session) => Use(session, application =>
    {
        dynamic account = GetOwnAccount(session, application);
        return new UserSettings((bool)account.VacationMessageIsOn, (string)account.VacationSubject, (string)account.VacationMessage, (bool)account.ForwardEnabled,
            (string)account.ForwardAddress, (bool)account.ForwardKeepOriginal, (bool)account.SignatureEnabled, (string)account.SignatureHTML, (string)account.PersonFirstName,
            (string)account.PersonLastName, (int)account.QuotaUsed, (int)account.AdminLevel);
    });

    public void SaveUserSettings(MailSession session, UserSettings data) => Use(session, application =>
    {
        dynamic account = GetOwnAccount(session, application);
        account.VacationMessageIsOn = data.VacationOn;
        account.VacationSubject = data.VacationSubject;
        account.VacationMessage = data.VacationMessage;
        account.ForwardEnabled = data.ForwardOn;
        account.ForwardAddress = data.ForwardAddress;
        account.ForwardKeepOriginal = data.ForwardKeep;
        account.SignatureEnabled = data.SignatureOn;
        account.SignatureHTML = MessageHtml.CleanOutgoing(data.SignatureHtml);
        account.SignaturePlainText = MessageHtml.ToText(data.SignatureHtml);
        account.Save();
        return true;
    });

    public void ChangePassword(MailSession session, string current, string password) => Use(session, application =>
    {
        if (current != session.Password)
            throw new UserException(HttpStatusCode.BadRequest, "wrongPassword");
        if (!(bool)application.Utilities.IsStrongPassword(session.User, password))
            throw new UserException(HttpStatusCode.BadRequest, "weakPassword");

        dynamic account = GetOwnAccount(session, application);
        account.Password = password;
        account.Save();
        return true;
    });
}
