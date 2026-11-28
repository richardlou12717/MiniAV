using System.Diagnostics;

internal static class ClamPackagedCliRegression
{
    internal static async Task RunAsync(string package)
    {
        var cli = Path.Combine(Path.GetFullPath(package), "MiniAV.Cli", "MiniAV.Cli.exe");
        if (!File.Exists(cli)) throw new FileNotFoundException("Packaged preview CLI is missing.", cli);

        var scratch = Directory.CreateTempSubdirectory("miniav packaged cli-");
        try
        {
            // Reuse the regression apphost as a harmless stand-in for clamscan.exe.
            foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory))
                File.Copy(file, Path.Combine(scratch.FullName, Path.GetFileName(file)));
            var scanner = Path.Combine(scratch.FullName, "clamscan.exe");
            File.Copy(Path.Combine(scratch.FullName, "MiniAV.ClamAV.Regression.exe"), scanner);

            foreach (var (name, exit, line) in new[]
            {
                ("clean sample.txt", 0, "NO_MATCH "),
                ("matched sample.txt", 1, "MATCHED [MiniAV.Test.Fixture: ClamAV] "),
                ("diagnostic sample.txt", 3, "ClamAV reported diagnostics; scan incomplete."),
            })
            {
                var target = Path.Combine(scratch.FullName, name);
                await File.WriteAllTextAsync(target, "Harmless MiniAV package smoke fixture.");
                await CheckAsync(cli, scanner, target, exit, line);
            }
            Console.WriteLine("M3.3 packaged CLI preview passed clean, match and incomplete scan smoke");
        }
        finally { scratch.Delete(recursive: true); }
    }

    private static async Task CheckAsync(string cli, string scanner, string target,
        int expectedExit, string expectedOutput)
    {
        var info = new ProcessStartInfo(cli)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(target)!
        };
        foreach (var arg in new[] { "--path", target, "--engine", "clamav-preview", "--clamav-exe", scanner })
            info.ArgumentList.Add(arg);

        using var process = Process.Start(info) ?? throw new IOException("Could not launch packaged CLI.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), stdout, stderr);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            throw new TimeoutException("Packaged preview CLI smoke timed out.");
        }

        var output = await stdout;
        if (process.ExitCode != expectedExit || !output.Contains(expectedOutput, StringComparison.Ordinal))
            throw new Exception($"Packaged CLI exit {process.ExitCode}, expected {expectedExit}.{Environment.NewLine}" +
                output + await stderr);
    }

    internal static bool IsScannerFixture(string[] args) => args is
        ["--no-summary", "--infected", "--alert-exceeds-max=yes", "--follow-dir-symlinks=0",
         "--follow-file-symlinks=0", "--", _];

    internal static int RunScannerFixture(string target)
    {
        switch (Path.GetFileName(target))
        {
            case "clean sample.txt":
                return 0;
            case "matched sample.txt":
                Console.WriteLine($"{target}: MiniAV.Test.Fixture FOUND");
                return 1;
            case "diagnostic sample.txt":
                Console.Error.WriteLine("MiniAV synthetic scanner diagnostic.");
                return 0;
            default:
                return 2;
        }
    }
}
