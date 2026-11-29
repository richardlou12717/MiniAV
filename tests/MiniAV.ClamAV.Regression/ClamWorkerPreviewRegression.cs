using MiniAV.Core;
using MiniAV.Engines.ClamAV;

internal static class ClamWorkerPreviewRegression
{
    internal static async Task RunAsync()
    {
        var scratch = Directory.CreateTempSubdirectory("miniav-preview-regression-");
        var fakeWorker = Path.Combine(scratch.FullName, "MiniAV.ClamAV.Worker.exe");
        var target = Path.Combine(scratch.FullName, "harmless.txt");
        var marker = target + ".cleanup-fixture";
        try
        {
            foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory))
                File.Copy(file, Path.Combine(scratch.FullName, Path.GetFileName(file)));
            File.Copy(Path.Combine(scratch.FullName, "MiniAV.ClamAV.Regression.exe"), fakeWorker);
            await File.WriteAllTextAsync(target, "harmless");
            var executable = Path.Combine(scratch.FullName, "clamscan.exe");

            async Task<ScanResult> ScanAsync(string scenario)
            {
                var engine = new SupervisedClamAvScanEngine(fakeWorker, executable, scratch.FullName);
                return await engine.ScanFileAsync(Path.Combine(scratch.FullName, scenario));
            }

            if ((await ScanAsync("complete")).Status != ScanStatus.NoMatch)
                throw new Exception("Preview did not accept a valid Worker result.");
            foreach (var scenario in new[] { "abnormal-exit", "truncated", "oversized" })
            {
                if ((await ScanAsync(scenario)).Status != ScanStatus.Error)
                    throw new Exception($"Preview accepted the {scenario} Worker result.");
            }

            var poisoned = new SupervisedClamAvScanEngine(fakeWorker, executable, scratch.FullName);
            var first = await poisoned.ScanFileAsync(target);
            var second = await poisoned.ScanFileAsync(target);
            if (first.Status != ScanStatus.Error || first.Message?.Contains("cleanup could not be confirmed") != true ||
                second.Status != ScanStatus.Error || second.Message?.Contains("launches are disabled") != true)
                throw new Exception("Preview did not block launches after unconfirmed cleanup.");
            Console.WriteLine("M3.3 packaged Worker supervision rejected invalid results and blocked unsafe relaunch");
        }
        finally
        {
            if (File.Exists(marker))
            {
                var leftover = await File.ReadAllTextAsync(marker);
                File.Delete(leftover);
                Directory.Delete(Path.GetDirectoryName(leftover)!);
            }
            scratch.Delete(recursive: true);
        }
    }

    internal static async Task<int> RunFakeWorkerAsync(string resultPath, string target)
    {
        switch (Path.GetFileName(target))
        {
            case "complete":
                await ClamWorkerProtocol.WriteAsync(resultPath, new(target, ScanStatus.NoMatch));
                return 0;
            case "abnormal-exit":
                await ClamWorkerProtocol.WriteAsync(resultPath, new(target, ScanStatus.NoMatch));
                return 9;
            case "truncated":
                await File.WriteAllTextAsync(resultPath, "{");
                return 0;
            case "oversized":
                await File.WriteAllBytesAsync(resultPath, new byte[64 * 1024]);
                return 0;
            case "harmless.txt":
                var leftover = Path.Combine(Path.GetDirectoryName(resultPath)!, "leftover");
                await File.WriteAllTextAsync(target + ".cleanup-fixture", leftover);
                await File.WriteAllTextAsync(leftover, "simulated cleanup failure");
                await ClamWorkerProtocol.WriteAsync(resultPath, new(target, ScanStatus.NoMatch));
                return 0;
            default:
                return 2;
        }
    }
}
