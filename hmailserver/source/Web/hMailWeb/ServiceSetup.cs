// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Diagnostics;
using System.Net;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace hMailServer.Web;

/// <summary>
/// Used by the setup program: "hMailWeb.exe /install [port]" and "hMailWeb.exe /uninstall". Both can
/// be run again at any time. The service has an account of its own, which can only read its own
/// settings and ask the mail server to be administered, for which it still needs a password.
/// </summary>
internal static class ServiceSetup
{
    private const string Account = @"NT SERVICE\" + WindowsService.Name;
    private const string FirewallRule = "hMail V2 Web";

    // The COM API of hMailServer.exe.
    private const string AppIdKey = @"SOFTWARE\Classes\AppID\{5EDEC473-39E0-43F6-A234-1947071721C8}";

    // COM_RIGHTS_EXECUTE, COM_RIGHTS_EXECUTE_LOCAL and COM_RIGHTS_ACTIVATE_LOCAL.
    private const int LocalActivation = 1 | 2 | 8;

    // What Windows uses if nothing is set: the user at the computer, SYSTEM and administrators.
    private const string DefaultLaunchPermission = "O:BAG:BAD:(A;;CCDCLCSWRP;;;IU)(A;;CCDCLCSWRP;;;SY)(A;;CCDCLCSWRP;;;BA)";

    public static string DefaultDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "hMailServer", "Web");

    public static int Install(int port)
    {
        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "The port must be between 1 and 65535.");

        string program = Environment.ProcessPath!;
        bool exists = Run("sc.exe", "query", WindowsService.Name) == 0;

        Require(Run("sc.exe", exists ? "config" : "create", WindowsService.Name, "binPath=", $"\"{program}\"", "start=", "delayed-auto", "obj=", Account,
            "DisplayName=", "hMail V2 Web"), "The service could not be created.");
        Run("sc.exe", "description", WindowsService.Name, "Web mail, calendar, contacts and ActiveSync for hMail V2.");
        Run("sc.exe", "failure", WindowsService.Name, "reset=", "86400", "actions=", "restart/60000/restart/60000/restart/300000");

        CheckOwner(Path.GetDirectoryName(DefaultDirectory)!);
        CheckOwner(DefaultDirectory);
        CheckOwner(Path.Combine(DefaultDirectory, "appsettings.json"));

        SecurityIdentifier account = GetServiceSid(WindowsService.Name);
        CreateDirectory(DefaultDirectory, account);

        string settings = Path.Combine(DefaultDirectory, "appsettings.json");
        if (File.Exists(settings))
            port = ReadPort(settings) ?? port;
        else
            CreateSettings(DefaultDirectory, port);

        using (RegistryKey? key = Registry.LocalMachine.OpenSubKey(AppIdKey, writable: true))
        {
            if (key == null)
                Console.Error.WriteLine("The COM API is not registered, so the administration will not be available.");
            else
                key.SetValue("LaunchPermission", AddLaunchPermission(key.GetValue("LaunchPermission") as byte[] ?? GetMachinePermission(), account), RegistryValueKind.Binary);
        }

        // Replaced, since the port may be another one.
        Run("netsh.exe", "advfirewall", "firewall", "delete", "rule", "name=" + FirewallRule);
        if (Run("netsh.exe", "advfirewall", "firewall", "add", "rule", "name=" + FirewallRule, "dir=in", "action=allow", "protocol=TCP", "localport=" + port, "program=" + program) != 0)
            Console.Error.WriteLine("The firewall rule could not be created.");

        Require(Run("sc.exe", "start", WindowsService.Name), "The service could not be started. The reason is in the event log of Windows.");
        return 0;
    }

    /// <summary>The settings, the certificate and the state of the devices are kept.</summary>
    public static int Uninstall()
    {
        Run("sc.exe", "stop", WindowsService.Name);
        Run("sc.exe", "delete", WindowsService.Name);
        Run("netsh.exe", "advfirewall", "firewall", "delete", "rule", "name=" + FirewallRule);

        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(AppIdKey, writable: true);
        if (key?.GetValue("LaunchPermission") is byte[] permission)
            key.SetValue("LaunchPermission", RemoveLaunchPermission(permission, GetServiceSid(WindowsService.Name)), RegistryValueKind.Binary);
        return 0;
    }

    /// <summary>Windows calculates the identifier from the name, so it's known before the service exists.</summary>
    internal static SecurityIdentifier GetServiceSid(string name)
    {
        byte[] hash = SHA1.HashData(Encoding.Unicode.GetBytes(name.ToUpperInvariant()));
        return new SecurityIdentifier("S-1-5-80-" + string.Join('-', Enumerable.Range(0, 5).Select(index => BitConverter.ToUInt32(hash, index * 4))));
    }

    internal static byte[] AddLaunchPermission(byte[]? existing, SecurityIdentifier account)
    {
        RawSecurityDescriptor descriptor = existing == null ? new RawSecurityDescriptor(DefaultLaunchPermission) : new RawSecurityDescriptor(existing, 0);
        Remove(descriptor, account);
        descriptor.DiscretionaryAcl!.InsertAce(descriptor.DiscretionaryAcl.Count, new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, LocalActivation, account, false, null));
        return ToBytes(descriptor);
    }

    internal static byte[] RemoveLaunchPermission(byte[] existing, SecurityIdentifier account)
    {
        var descriptor = new RawSecurityDescriptor(existing, 0);
        Remove(descriptor, account);
        return ToBytes(descriptor);
    }

    private static void Remove(RawSecurityDescriptor descriptor, SecurityIdentifier account)
    {
        RawAcl list = descriptor.DiscretionaryAcl ?? throw new InvalidOperationException("The permissions of the COM API are not valid.");
        for (int index = list.Count - 1; index >= 0; index--)
        {
            if (list[index] is CommonAce entry && entry.SecurityIdentifier == account)
                list.RemoveAce(index);
        }
    }

    private static byte[] ToBytes(RawSecurityDescriptor descriptor)
    {
        byte[] result = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(result, 0);
        return result;
    }

    private static byte[]? GetMachinePermission()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Ole");
        return key?.GetValue("DefaultLaunchPermission") as byte[];
    }

    /// <summary>
    /// All users of a computer can create folders in ProgramData. One who did that before the
    /// installation could change the settings, and get the passwords of the others.
    /// </summary>
    internal static void CheckOwner(string path)
    {
        if (!Path.Exists(path))
            return;

        FileSystemSecurity security = Directory.Exists(path) ? new DirectoryInfo(path).GetAccessControl(AccessControlSections.Owner) : new FileInfo(path).GetAccessControl(AccessControlSections.Owner);
        var owner = (SecurityIdentifier?)security.GetOwner(typeof(SecurityIdentifier));

        if (owner?.IsWellKnown(WellKnownSidType.LocalSystemSid) != true && owner?.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) != true)
            throw new InvalidOperationException($"{path} does not belong to the administrators. Check what is in it, and make the group Administrators its owner.");
    }

    // The private key of the certificate is in here, so that users of the computer can't read it.
    private static void CreateDirectory(string path, SecurityIdentifier account)
    {
        const InheritanceFlags Everything = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, Everything, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, Everything, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.ReadAndExecute, Everything, PropagationFlags.None, AccessControlType.Allow));

        var directory = new DirectoryInfo(path);
        if (directory.Exists)
        {
            // The administrator may have changed the permissions on purpose.
            security = directory.GetAccessControl();
            security.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.ReadAndExecute, Everything, PropagationFlags.None, AccessControlType.Allow));
            directory.SetAccessControl(security);
        }
        else
            directory.Create(security);

        // The only thing which the service writes.
        DirectoryInfo devices = directory.CreateSubdirectory("Devices");
        DirectorySecurity writable = devices.GetAccessControl();
        writable.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.Modify, Everything, PropagationFlags.None, AccessControlType.Allow));
        devices.SetAccessControl(writable);
    }

    internal static void CreateSettings(string directory, int port)
    {
        string certificate = Path.Combine(directory, "certificate.pfx");
        if (!File.Exists(certificate))
            File.WriteAllBytes(certificate, CreateCertificate());

        var settings = new Dictionary<string, object>
        {
            ["Kestrel"] = new { Endpoints = new { Web = new { Url = $"https://*:{port}", Certificate = new { Path = certificate, Password = "" } } } },
            ["hMail"] = new { EnableActiveSync = false, EnableAdministration = true }
        };
        File.WriteAllText(Path.Combine(directory, "appsettings.json"), JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Encrypts the connections until the administrator sets a certificate which browsers trust.</summary>
    private static byte[] CreateCertificate()
    {
        string host = Dns.GetHostName();
        string fullName;
        try
        {
            fullName = Dns.GetHostEntry(host).HostName;
        }
        catch (System.Net.Sockets.SocketException)
        {
            fullName = host;
        }

        using RSA key = RSA.Create(3072);
        var request = new CertificateRequest("CN=" + fullName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        var names = new SubjectAlternativeNameBuilder();
        foreach (string name in new[] { fullName, host, "localhost" }.Distinct(StringComparer.OrdinalIgnoreCase))
            names.AddDnsName(name);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(5));
        return certificate.Export(X509ContentType.Pfx);
    }

    /// <summary>The administrator may have chosen another port since the installation.</summary>
    internal static int? ReadPort(string path)
    {
        IConfigurationRoot settings = new ConfigurationBuilder().AddJsonFile(path).Build();
        string? url = settings["Kestrel:Endpoints:Web:Url"];
        return url != null ? BindingAddress.Parse(url).Port : null;
    }

    private static void Require(int exitCode, string message)
    {
        if (exitCode != 0)
            throw new InvalidOperationException($"{message} ({exitCode})");
    }

    private static int Run(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);

        using Process process = Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode;
    }
}
