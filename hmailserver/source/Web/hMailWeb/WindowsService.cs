// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Runtime.InteropServices;

namespace hMailServer.Web;

/// <summary>
/// Tells Windows that the service has started, and stops the application when Windows asks for it.
/// Does nothing if the program was started by hand.
/// </summary>
internal sealed unsafe partial class WindowsService(IHostApplicationLifetime lifetime, ILogger<WindowsService> logger) : IHostedService
{
    public const string Name = "hMailWeb";

    private const int OwnProcess = 0x10;
    private const int Stopped = 1, StopPending = 3, Running = 4;
    private const int AcceptStop = 1, AcceptShutdown = 4;
    private const int ControlStop = 1, ControlInterrogate = 4, ControlShutdown = 5;

    private static WindowsService? _instance;

    private readonly ManualResetEventSlim _started = new();
    private readonly ManualResetEventSlim _stopped = new();
    private nint _handle;

    public Task StartAsync(CancellationToken cancel)
    {
        _instance = this;
        lifetime.ApplicationStopped.Register(_stopped.Set);

        // Returns when the service has stopped, so it needs a thread of its own.
        var thread = new Thread(Dispatch) { IsBackground = true, Name = "Windows service" };
        thread.Start();

        lifetime.ApplicationStarted.Register(_started.Set);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;

    private void Dispatch()
    {
        fixed (char* name = Name)
        {
            ServiceEntry* table = stackalloc ServiceEntry[2];
            table[0] = new ServiceEntry { Name = name, Main = &ServiceMain };
            table[1] = default;

            // Fails with 1063 when the program was not started by Windows.
            if (!StartServiceCtrlDispatcherW(table) && Marshal.GetLastPInvokeError() != 1063)
                logger.LogError("The connection to the service manager failed. Windows error code: {Error}", Marshal.GetLastPInvokeError());
        }
    }

    [UnmanagedCallersOnly]
    private static void ServiceMain(int count, char** arguments)
    {
        WindowsService service = _instance!;

        fixed (char* name = Name)
            service._handle = RegisterServiceCtrlHandlerExW(name, &OnControl, 0);

        service._started.Wait();
        service.Report(Running);
        service._stopped.Wait();
        service.Report(Stopped);
    }

    [UnmanagedCallersOnly]
    private static int OnControl(int control, int type, nint data, nint context)
    {
        if (control is ControlStop or ControlShutdown)
        {
            _instance!.Report(StopPending);
            _instance.StopApplication();
        }

        return control is ControlStop or ControlShutdown or ControlInterrogate ? 0 : 120;
    }

    private void StopApplication() => ThreadPool.QueueUserWorkItem(_ => lifetime.StopApplication());

    private void Report(int state)
    {
        var status = new ServiceStatus
        {
            Type = OwnProcess,
            State = state,
            Accepted = state == Running ? AcceptStop | AcceptShutdown : 0,
            WaitHint = state == StopPending ? 30_000 : 0
        };
        SetServiceStatus(_handle, &status);
    }

    private struct ServiceEntry
    {
        public char* Name;
        public delegate* unmanaged<int, char**, void> Main;
    }

    private struct ServiceStatus
    {
        public int Type, State, Accepted, ExitCode, SpecificExitCode, CheckPoint, WaitHint;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StartServiceCtrlDispatcherW(ServiceEntry* table);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    private static partial nint RegisterServiceCtrlHandlerExW(char* name, delegate* unmanaged<int, int, nint, nint, int> handler, nint context);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetServiceStatus(nint handle, ServiceStatus* status);
}
