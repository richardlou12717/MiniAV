using System.Diagnostics;
using System.Security.Cryptography;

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
                await CheckAsync(cli, scratch.FullName, exit, line,
                    "--path", target, "--engine", "clamav-preview", "--clamav-exe", scanner);
            }
            var clean = Path.Combine(scratch.FullName, "clean sample.txt");
            await CheckAsync(cli, scratch.FullName, 0, "NO_MATCH ",
                "--path", clean, "--engine", "clamav", "--clamav-exe", scanner);

            var custom = Path.Combine(scratch.FullName, "custom signatures.json");
            var digest = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(clean)));
            await CheckAsync(cli, scratch.FullName, 0, "Added custom SHA-256 rule exact.",
                "--custom-add", custom, "exact", digest, "Harmless hash fixture");
            await CheckAsync(cli, scratch.FullName, 0, "Saved custom byte-pattern rule pattern.",
                "--custom-add-pattern", custom, "pattern", "4D ?? 41 56", "1", "Harmless byte fixture");
            await CheckAsync(cli, scratch.FullName, 1, "MATCHED [exact: Custom Signature Match]",
                "--path", clean, "--custom-db", custom);
            var bytes = Path.Combine(scratch.FullName, "byte sample.bin");
            await File.WriteAllBytesAsync(bytes, new byte[] { 0, 0x4d, 0x20, 0x41, 0x56 });
            await CheckAsync(cli, scratch.FullName, 1, "MATCHED [pattern: Custom Signature Match]",
                "--path", bytes, "--custom-db", custom);
            await CheckAsync(cli, scratch.FullName, 2, "Usage:",
                "--path", clean, "--engine", "clamav-preview", "--clamav-exe", scanner, "--custom-db", custom);
            Console.WriteLine("Combined Windows CLI package passed ClamAV and custom-signature smoke checks");
        }
        finally { scratch.Delete(recursive: true); }
    }

    private static async Task CheckAsync(string cli, string workingDirectory,
        int expectedExit, string expectedOutput, params string[] arguments)
    {
        var info = new ProcessStartInfo(cli)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDirectory
        };
        foreach (var arg in arguments)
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

        var output = await stdout + await stderr;
        if (process.ExitCode != expectedExit || !output.Contains(expectedOutput, StringComparison.Ordinal))
            throw new Exception($"Packaged CLI exit {process.ExitCode}, expected {expectedExit}.{Environment.NewLine}" +
                output);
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
