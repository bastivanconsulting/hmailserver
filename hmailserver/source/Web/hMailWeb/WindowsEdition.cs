// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Runtime.InteropServices;

namespace hMailServer.Web;

internal static partial class WindowsEdition
{
    private const int AnyServer = 29;

    [LibraryImport("shlwapi.dll", EntryPoint = "#437")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsOS(int type);

    public static bool IsServer() => OperatingSystem.IsWindows() && IsOS(AnyServer);
}
