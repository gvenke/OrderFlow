using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using OrderFlow.SharedInfrastructure.Testing;

// The .NET runtime looks for a global StartupHook.Initialize in the hook assembly.
internal static class StartupHook
{
    public static void Initialize()
    {
        if (!OperatingSystem.IsWindows() || Debugger.IsAttached ||
            !int.TryParse(Environment.GetEnvironmentVariable(TestServiceDebugging.TestRunnerIdVariable), out var runnerId))
        {
            return;
        }

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (OperatingSystem.IsWindows())
                    VisualStudioTestDebugger.Attach(runnerId, Environment.ProcessId);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            throw new InvalidOperationException("Could not attach the service to the Visual Studio test debugging session.", failure);
    }
}

[SupportedOSPlatform("windows")]
internal static class VisualStudioTestDebugger
{
    public static void Attach(int runnerId, int serviceId)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(20))
        {
            try
            {
                if (Debugger.IsAttached || TryAttach(runnerId, serviceId))
                    return;
            }
            catch (COMException exception) when ((uint)exception.HResult is 0x80010001 or 0x8001010A)
            {
                // Visual Studio may temporarily reject automation while resuming the test.
            }

            Thread.Sleep(TimeSpan.FromMilliseconds(200));
        }

        throw new InvalidOperationException($"No Visual Studio debugging session could attach service {serviceId} for test runner {runnerId}.");
    }

    private static bool TryAttach(int runnerId, int serviceId)
    {
        Marshal.ThrowExceptionForHR(GetRunningObjectTable(0, out var table));
        Marshal.ThrowExceptionForHR(CreateBindCtx(0, out var bindContext));
        table.EnumRunning(out var entries);
        var monikers = new IMoniker[1];

        while (entries.Next(1, monikers, IntPtr.Zero) == 0)
        {
            var moniker = monikers[0];
            moniker.GetDisplayName(bindContext, null, out var name);
            if (!name.StartsWith("!VisualStudio.DTE.", StringComparison.OrdinalIgnoreCase) ||
                table.GetObject(moniker, out var instance) != 0)
            {
                continue;
            }

            dynamic visualStudio = instance;
            dynamic debugger = visualStudio.Debugger;
            if (FindProcess(debugger.DebuggedProcesses, runnerId) is null)
                continue;

            if (FindProcess(debugger.DebuggedProcesses, serviceId) is not null)
                return true;

            dynamic? service = FindProcess(debugger.LocalProcesses, serviceId);
            if (service is null)
                return false;

            service.Attach();
            return true;
        }

        return false;
    }

    private static object? FindProcess(dynamic processes, int processId)
    {
        for (var index = 1; index <= (int)processes.Count; index++)
        {
            dynamic process = processes.Item(index);
            if ((int)process.ProcessID == processId)
                return process;
        }

        return null;
    }

    [DllImport("ole32.dll")]
    private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable table);

    [DllImport("ole32.dll")]
    private static extern int CreateBindCtx(int reserved, out IBindCtx bindContext);
}

namespace OrderFlow.SharedInfrastructure.Testing
{
    public static class TestServiceDebugging
    {
        internal const string TestRunnerIdVariable = "ORDERFLOW_TEST_DEBUG_RUNNER_PID";

        public static bool IsEnabled => OperatingSystem.IsWindows() && Debugger.IsAttached;

        public static TimeSpan AllowDebuggerTime(TimeSpan timeout) =>
            IsEnabled ? TimeSpan.FromMinutes(5) : timeout;

        public static void Configure(ProcessStartInfo startInfo)
        {
            if (!IsEnabled)
                return;

            const string hooksVariable = "DOTNET_STARTUP_HOOKS";
            var hook = typeof(StartupHook).Assembly.Location;
            if (startInfo.Environment.TryGetValue(hooksVariable, out var existing) && !string.IsNullOrEmpty(existing))
                hook = existing + Path.PathSeparator + hook;

            // Apply the hook to the service process, after dotnet run finishes building.
            startInfo.ArgumentList.Add("--environment");
            startInfo.ArgumentList.Add($"{hooksVariable}={hook}");
            startInfo.ArgumentList.Add("--environment");
            startInfo.ArgumentList.Add($"{TestRunnerIdVariable}={Environment.ProcessId}");
        }
    }
}
