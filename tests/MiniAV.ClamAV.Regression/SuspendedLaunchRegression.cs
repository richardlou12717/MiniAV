using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MiniAV.Core;
using MiniAV.Engines.ClamAV;

// Windows-only test prototype. Not wired into production ClamProcessRunner.
// Proves native suspended creation + Job assignment before the main thread resumes.
internal static class SuspendedLaunchRegression
{
    private const uint CreateSuspended = 0x00000004;
    private const uint CreateNoWindow = 0x08000000;
    private const uint StillActive = 259;

    internal static async Task RunAsync()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        var start = new StartupInfo { Cb = (uint)Marshal.SizeOf<StartupInfo>() };
        // The harmless child exits immediately once its primary thread is resumed.
        var line = new StringBuilder("\"" + cmd + "\" /d /c exit 0");
        if (!CreateProcessW(cmd, line, IntPtr.Zero, IntPtr.Zero, false,
            CreateSuspended | CreateNoWindow, IntPtr.Zero, null, ref start, out var native))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CREATE_SUSPENDED failed.");

        try
        {
            using var child = Process.GetProcessById(checked((int)native.ProcessId));
            // An exit before Job attachment would violate this test's safety invariant.
            if (child.HasExited) throw new Exception("FAIL: suspended process executed before attachment.");
            using var job = ClamJob.Attach(child, 128L * 1024 * 1024);
            if (!NativeJobTest.IsProcessInJob(child.Handle, IntPtr.Zero, out var inJob) || !inJob)
                throw new Exception("FAIL: suspended child is not in a Job.");
            if (child.HasExited) throw new Exception("FAIL: child exited before resume.");
            var result = ResumeThread(native.ThreadHandle);
            if (result == uint.MaxValue || result != 1)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unexpected ResumeThread result.");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await child.WaitForExitAsync(timeout.Token);
            if (child.ExitCode != 0) throw new Exception("FAIL: resumed worker returned " + child.ExitCode);
            Console.WriteLine("Suspended-launch Job-before-resume regression passed");
        }
        finally
        {
            // Includes failure before ResumeThread: no indefinitely suspended child.
            if (GetExitCodeProcess(native.ProcessHandle, out var code) && code == StillActive)
                TerminateProcess(native.ProcessHandle, 90);
            CloseHandle(native.ThreadHandle);
            CloseHandle(native.ProcessHandle);
        }
    }


    // Deliberately fail before Job assignment/resume: cleanup must terminate the
    // still-suspended child. This tests the failure path without executing payloads.
    internal static void RunFailureCleanup()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        var start = new StartupInfo { Cb = (uint)Marshal.SizeOf<StartupInfo>() };
        var line = new StringBuilder("\"" + cmd + "\" /d /c exit 0");
        if (!CreateProcessW(cmd, line, IntPtr.Zero, IntPtr.Zero, false,
            CreateSuspended | CreateNoWindow, IntPtr.Zero, null, ref start, out var native))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CREATE_SUSPENDED failed.");
        try
        {
            if (!GetExitCodeProcess(native.ProcessHandle, out var code) || code != StillActive)
                throw new Exception("FAIL: test child already exited.");
            // Simulate failure before attachment: never call ResumeThread.
        }
        finally
        {
            if (!TerminateProcess(native.ProcessHandle, 90))
            {
                CloseHandle(native.ThreadHandle);
                CloseHandle(native.ProcessHandle);
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not terminate suspended test process.");
            }
            var wait = WaitForSingleObject(native.ProcessHandle, 5000);
            CloseHandle(native.ThreadHandle);
            CloseHandle(native.ProcessHandle);
            if (wait != 0) throw new Exception("FAIL: suspended test child was not reaped.");
        }
        Console.WriteLine("Suspended-launch failure-cleanup regression passed");
    }

    internal static async Task RunCompletedScanWithDescendantAsync()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var host = Environment.ProcessPath ?? throw new InvalidOperationException("Missing process path.");
        var arguments = new List<string>();
        if (Path.GetFileName(host).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            arguments.Add(typeof(SuspendedLaunchRegression).Assembly.Location);
        var marker = Path.GetTempFileName();
        arguments.Add("--native-completed-scan-fixture");
        arguments.Add(marker);

        Process? descendant = null;
        try
        {
            var result = await WindowsSuspendedLauncher.RunAsync(host, arguments, null,
                768L * 1024 * 1024, 4096, TimeSpan.FromSeconds(20), CancellationToken.None,
                useOverlappedOutputPipes: true,
                beforeJobAccountingQueryTestHook: () =>
                {
                    if (descendant is not null) return;
                    var pid = int.Parse(File.ReadAllText(marker), System.Globalization.CultureInfo.InvariantCulture);
                    descendant = Process.GetProcessById(pid);
                    _ = descendant.Handle; // Keep the original process identity through cleanup.
                    if (descendant.HasExited)
                        throw new Exception("Expected a live descendant at the first Job accounting query.");
                },
                afterJobCloseTestHook: () =>
                {
                    if (descendant is null || !descendant.HasExited || descendant.ExitCode != 91)
                        throw new Exception("Expected the live descendant to exit via explicit Job termination.");
                });
            if (result.ExitCode != 0 || result.StandardOutput.Trim() != "SCAN_COMPLETE" ||
                result.StandardError.Length != 0)
                throw new Exception("Unexpected completed-scan output or exit code.");
            Console.WriteLine("M3.3 completed scan live descendant terminated before returning the result");
        }
        finally
        {
            descendant?.Dispose();
            File.Delete(marker);
        }
    }

    internal static void StartCompletedScanDescendant(string marker)
    {
        StartIdleFixtureDescendant(marker);
        Console.WriteLine("SCAN_COMPLETE");
    }

    private static void StartIdleFixtureDescendant(string marker)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var exe = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var line = new StringBuilder("\"" + exe +
            "\" -NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 60\"");
        var start = new StartupInfo { Cb = (uint)Marshal.SizeOf<StartupInfo>() };
        // The worker stays in the Job but inherits none of the scanner's pipe handles.
        if (!CreateProcessW(exe, line, IntPtr.Zero, IntPtr.Zero, false,
            CreateNoWindow, IntPtr.Zero, null, ref start, out var native))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not start the fixture descendant.");
        try
        {
            File.WriteAllText(marker, native.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            CloseHandle(native.ThreadHandle);
            CloseHandle(native.ProcessHandle);
        }
    }

    internal static async Task RunIsolatedReaderSupervisorAsync()
    {
        await RunSupervisedWorkerAsync("--native-isolated-reader-worker", [], async (worker, job, marker) =>
        {
            var readiness = Stopwatch.StartNew();
            while (!File.Exists(marker))
            {
                if (worker.HasExited)
                    throw new IOException($"Reader worker exited before reaching deferred cleanup ({worker.ExitCode}).");
                if (readiness.Elapsed >= TimeSpan.FromSeconds(10))
                    throw new TimeoutException("Reader worker did not reach deferred cleanup.");
                await Task.Delay(40);
            }
            var activeMembers = job.GetActiveProcessCount();
            if (worker.HasExited || activeMembers == 0)
                throw new IOException($"Expected a live worker with a deferred reader (active Job members: {activeMembers}).");
            await ReapSupervisedWorkerAsync(worker, job);
        });
        Console.WriteLine("M3.3 supervisor reaped isolated worker with pending overlapped read");
    }

    internal static async Task RunSupervisedResultProtocolAsync()
    {
        Task<byte> RunCaseAsync(string scenario) => RunSupervisedResultAsync(
            "--native-isolated-result-worker", [scenario], TimeSpan.FromSeconds(5));

        if (await RunCaseAsync("complete") != 1)
            throw new Exception("Complete worker result did not round-trip.");
        foreach (var scenario in new[] { "truncated", "oversized" })
        {
            try
            {
                await RunCaseAsync(scenario);
                throw new Exception($"The {scenario} worker result unexpectedly passed.");
            }
            catch (InvalidDataException) { }
        }
        try
        {
            await RunCaseAsync("timeout");
            throw new Exception("A timed-out worker returned a result.");
        }
        catch (TimeoutException ex) when (ex.Message == "Result worker exceeded its execution deadline.") { }

        Console.WriteLine("M3.3 isolated worker result bounds and timeout checks passed");
    }

    internal static async Task RunSupervisedRealClamAsync(string executable, string? database)
    {
        if (!Path.IsPathFullyQualified(executable) || !File.Exists(executable) ||
            !Path.GetFileName(executable).Equals("clamscan.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("An existing absolute clamscan.exe path is required.");
        if (database is not null && (!Path.IsPathFullyQualified(database) || !Directory.Exists(database)))
            throw new ArgumentException("Database directory must be an existing absolute directory.");

        var directory = Directory.CreateTempSubdirectory("miniav-supervised-clam-");
        var sample = Path.Combine(directory.FullName, "harmless sample with spaces.txt");
        try
        {
            await File.WriteAllTextAsync(sample, "Harmless MiniAV supervised ClamAV integration fixture.");
            var arguments = database is null ? new[] { executable, sample } : [executable, sample, database];
            var outcome = await RunSupervisedResultAsync("--native-isolated-real-clam-worker", arguments,
                TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(15), 2L * 1024 * 1024 * 1024);
            if (outcome != 0)
                throw new IOException($"Supervised real ClamAV scan returned outcome {outcome}, expected NoMatch (0).");
            Console.WriteLine("M3.3 supervised real ClamAV worker returned NoMatch for the harmless file");
        }
        finally
        {
            File.Delete(sample);
            directory.Delete();
        }
    }

    internal static async Task ScanSupervisedFixtureAsync(
        string resultPath, string executable, string sample, string? database)
    {
        var engine = new ClamAvScanEngine(executable, database,
            processTimeout: TimeSpan.FromMinutes(3),
            processRunner: new NativeClamProcessRunnerPrototype());
        var result = await engine.ScanFileAsync(sample);
        byte outcome = result.Status switch
        {
            ScanStatus.NoMatch => 0,
            ScanStatus.Matched => 1,
            _ => 2
        };
        if (outcome != 0)
        {
            var diagnostic = $"{result.Status}: {result.Message}";
            await File.WriteAllTextAsync(resultPath + ".error", diagnostic[..Math.Min(256, diagnostic.Length)]);
        }
        await File.WriteAllBytesAsync(resultPath, [(byte)'M', (byte)'A', (byte)'V', (byte)'1', outcome]);
    }

    internal static async Task RunSupervisedResultCancellationAsync()
    {
        using var cancellation = new CancellationTokenSource();
        using var monitorDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        Task? monitor = null;
        Process? descendant = null;

        async Task CancelAfterPublicationAsync(Process worker, string resultPath)
        {
            while (new FileInfo(resultPath) is not { Exists: true, Length: 5 })
                await Task.Delay(40, monitorDeadline.Token);
            var pid = int.Parse(File.ReadAllText(resultPath + ".pid"),
                System.Globalization.CultureInfo.InvariantCulture);
            descendant = Process.GetProcessById(pid);
            _ = descendant.Handle;
            if (worker.HasExited || descendant.HasExited)
                throw new Exception("Expected both Worker and descendant to be alive before cancellation.");
            cancellation.Cancel();
        }

        try
        {
            await RunSupervisedResultAsync("--native-isolated-result-worker", ["cancel-tree"],
                TimeSpan.FromSeconds(12), cancellationToken: cancellation.Token,
                workerStartedTestHook: (worker, resultPath) =>
                    monitor = CancelAfterPublicationAsync(worker, resultPath));
            throw new Exception("A cancelled worker returned a result.");
        }
        catch (OperationCanceledException ex) when (ex.CancellationToken == cancellation.Token &&
            cancellation.IsCancellationRequested)
        {
            await (monitor ?? throw new Exception("Cancellation monitor was not started."));
            if (descendant is null || !descendant.HasExited || descendant.ExitCode != 91)
                throw new Exception("Cancellation did not explicitly terminate the live descendant.");
        }
        finally
        {
            monitorDeadline.Cancel();
            try
            {
                if (monitor is not null) await monitor;
            }
            catch (OperationCanceledException) when (monitorDeadline.IsCancellationRequested) { }
            finally { descendant?.Dispose(); }
        }

        Console.WriteLine("M3.3 supervisor reaped the cancelled worker tree and rejected its published result");
    }

    private static async Task<byte> RunSupervisedResultAsync(string command,
        IReadOnlyList<string> arguments, TimeSpan timeout, long memoryLimit = 768L * 1024 * 1024,
        CancellationToken cancellationToken = default, Action<Process, string>? workerStartedTestHook = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        byte result = 0;
        await RunSupervisedWorkerAsync(command, arguments, async (worker, job, resultPath) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout);
            workerStartedTestHook?.Invoke(worker, resultPath);
            try
            {
                await worker.WaitForExitAsync(deadline.Token);
                while (job.GetActiveProcessCount() != 0)
                    await Task.Delay(40, deadline.Token);
                deadline.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
            {
                var callerCancelled = cancellationToken.IsCancellationRequested;
                Exception operationFailure = callerCancelled
                    ? new OperationCanceledException("Result worker cancelled by the caller.", ex, cancellationToken)
                    : new TimeoutException("Result worker exceeded its execution deadline.", ex);
                try
                {
                    if (!worker.HasExited || job.GetActiveProcessCount() != 0)
                        await ReapSupervisedWorkerAsync(worker, job);
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Worker operation and Job cleanup both failed.",
                        operationFailure, cleanupFailure);
                }
                throw operationFailure;
            }
            if (worker.ExitCode != 0)
                throw new IOException($"Result worker did not exit cleanly ({worker.ExitCode}).");
            result = ReadWorkerResult(resultPath);
            if (result != 0 && File.Exists(resultPath + ".error"))
            {
                using var diagnostic = new StreamReader(resultPath + ".error");
                var buffer = new char[256];
                var length = diagnostic.ReadBlock(buffer, 0, buffer.Length);
                throw new IOException("Supervised worker scan diagnostic: " + new string(buffer, 0, length));
            }
        }, memoryLimit);
        return result;
    }

    private static byte ReadWorkerResult(string path)
    {
        using var stream = File.OpenRead(path);
        // Four version bytes, one outcome, and at most one byte to detect excess.
        Span<byte> packet = stackalloc byte[6];
        if (stream.ReadAtLeast(packet, packet.Length, false) != 5 ||
            !packet[..4].SequenceEqual("MAV1"u8) || packet[4] > 2)
            throw new InvalidDataException("Invalid isolated worker result packet.");
        return packet[4];
    }

    internal static async Task WriteSupervisedResultFixtureAsync(string path, string scenario)
    {
        byte[] packet = scenario switch
        {
            "complete" or "timeout" or "cancel-tree" => [(byte)'M', (byte)'A', (byte)'V', (byte)'1', 1],
            "truncated" => [(byte)'M', (byte)'A', (byte)'V', (byte)'1'],
            "oversized" => [(byte)'M', (byte)'A', (byte)'V', (byte)'1', 1, 0],
            _ => throw new ArgumentException("Unknown result fixture scenario.", nameof(scenario))
        };
        if (scenario == "cancel-tree") StartIdleFixtureDescendant(path + ".pid");
        await File.WriteAllBytesAsync(path, packet);
        if (scenario is "timeout" or "cancel-tree") await Task.Delay(TimeSpan.FromSeconds(30));
    }

    private static async Task ReapSupervisedWorkerAsync(Process worker, ClamJob job)
    {
        var workerWasAlive = !worker.HasExited;
        job.TerminateMembers();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await worker.WaitForExitAsync(deadline.Token);
        while (job.GetActiveProcessCount() != 0)
            await Task.Delay(40, deadline.Token);
        if (workerWasAlive && worker.ExitCode != 91)
            throw new IOException($"Expected explicit Job termination (91), got {worker.ExitCode}.");
    }

    private static async Task RunSupervisedWorkerAsync(string command, IReadOnlyList<string> arguments,
        Func<Process, ClamJob, string, Task> observe, long memoryLimit = 768L * 1024 * 1024)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var host = Environment.ProcessPath ?? throw new InvalidOperationException("Missing process path.");
        var args = new List<string>();
        if (Path.GetFileName(host).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            args.Add(typeof(SuspendedLaunchRegression).Assembly.Location);

        var directory = Directory.CreateTempSubdirectory("miniav-reader-supervisor-");
        var marker = Path.Combine(directory.FullName, "worker-output");
        args.Add(command);
        args.Add(marker);
        args.AddRange(arguments);
        try
        {
            var start = new StartupInfo { Cb = (uint)Marshal.SizeOf<StartupInfo>() };
            var line = new StringBuilder(WindowsArgumentEncoding.Build(host, args));
            // No redirected or inherited pipes between supervisor and worker.
            if (!CreateProcessW(host, line, IntPtr.Zero, IntPtr.Zero, false,
                CreateSuspended | CreateNoWindow, IntPtr.Zero, null, ref start, out var native))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not start reader worker.");

            try
            {
                using var worker = Process.GetProcessById(checked((int)native.ProcessId));
                using var job = ClamJob.Attach(worker, memoryLimit);
                if (ResumeThread(native.ThreadHandle) != 1)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not resume reader worker.");

                await observe(worker, job, marker);
            }
            finally
            {
                try
                {
                    if (WaitForSingleObject(native.ProcessHandle, 0) != 0)
                    {
                        TerminateProcess(native.ProcessHandle, 90);
                        if (WaitForSingleObject(native.ProcessHandle, 5000) != 0)
                            throw new IOException("Could not confirm reader worker exit.");
                    }
                }
                finally
                {
                    CloseHandle(native.ThreadHandle);
                    CloseHandle(native.ProcessHandle);
                }
            }
        }
        finally
        {
            File.Delete(marker + ".pid");
            File.Delete(marker + ".error");
            File.Delete(marker);
            directory.Delete();
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public uint Cb;
        public IntPtr Reserved;
        public IntPtr Desktop;
        public IntPtr Title;
        public uint X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute;
        public uint Flags;
        public ushort ShowWindow, Reserved2;
        public IntPtr Reserved2Pointer;
        public IntPtr StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr ProcessHandle;
        public IntPtr ThreadHandle;
        public uint ProcessId;
        public uint ThreadId;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessW(string application, StringBuilder commandLine,
        IntPtr processAttributes, IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint creationFlags,
        IntPtr environment, string? currentDirectory, ref StartupInfo startup,
        out ProcessInformation processInfo);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
