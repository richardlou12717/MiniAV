using MiniAV.Engines.ClamAV;

if (!OperatingSystem.IsWindows() || args.Length is < 5 or > 6 ||
    args[0] != "--scan" || !Path.IsPathFullyQualified(args[1]) ||
    !Path.IsPathFullyQualified(args[3]))
    return 2;

try
{
    long? maxFileBytes = null;
    if (args[4] != "-")
    {
        if (!long.TryParse(args[4], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var limit) || limit < 0)
            return 2;
        maxFileBytes = limit;
    }
    var engine = new ClamAvScanEngine(args[2], args.Length == 6 ? args[5] : null,
        processRunner: new NativeClamProcessRunnerPrototype());
    var result = await engine.ScanFileAsync(args[3], maxFileBytes);
    await ClamWorkerProtocol.WriteAsync(args[1], result);
    return 0;
}
catch
{
    return 2;
}
