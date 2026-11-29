using System.Text.Json;
using MiniAV.Core;
using MiniAV.Engines.Hash;

const string usage = """
    Usage:
      MiniAV.Cli --path <file-or-dir> --db <demo-signatures.json>
      MiniAV.Cli --path <file-or-dir> --custom-db <custom-signatures.json>
      MiniAV.Cli --custom-add <database> <id> <sha256> <name> [description] [source]
      MiniAV.Cli --custom-list <database>
      MiniAV.Cli --custom-add-pattern <database> <id> "<hex pattern>" <offset|any> <name> [description] [source]
      MiniAV.Cli --custom-edit-pattern <database> <id> "<hex pattern>" <offset|any> <name> [description] [source]
      MiniAV.Cli --custom-edit <database> <id> <sha256> <name> [description] [source]
      MiniAV.Cli --custom-delete <database> <id>
      MiniAV.Cli --custom-import <database> <source.json>
      MiniAV.Cli --custom-export <database> <new-destination.json>
      MiniAV.Cli --custom-enable|--custom-disable <database> <id>
    """;

if (args.Length > 0 && args[0] is "--custom-add" or "--custom-list" or "--custom-enable" or "--custom-disable"
    or "--custom-edit" or "--custom-delete" or "--custom-import" or "--custom-export"
    or "--custom-add-pattern" or "--custom-edit-pattern")
    return RunCustomCommand(args, usage);

if (args.Length != 4 || args[0] != "--path" || args[2] is not ("--db" or "--custom-db"))
{
    Console.Error.WriteLine(usage);
    return 2;
}

string target;
string databaseFile;
try
{
    target = Path.GetFullPath(args[1]);
    databaseFile = Path.GetFullPath(args[3]);
}
catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
{
    Console.Error.WriteLine($"Invalid path: {e.Message}");
    return 2;
}
if (!File.Exists(target) && !Directory.Exists(target))
{
    Console.Error.WriteLine($"Target does not exist: {target}");
    return 2;
}

HashScanEngine engine;
try
{
    engine = args[2] == "--custom-db" ? HashScanEngine.LoadCustom(databaseFile) : HashScanEngine.Load(databaseFile);
}
catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or NotSupportedException)
{
    Console.Error.WriteLine($"Cannot load signature DB: {e.Message}");
    return 2;
}

using var cancellation = new CancellationTokenSource();
ConsoleCancelEventHandler cancelHandler = (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};
Console.CancelKeyPress += cancelHandler;
try
{
var coordinator = new ScanCoordinator(engine);
var outcome = await coordinator.ScanAsync(new ScanRequest(target), result =>
{
    switch (result.Status)
    {
        case ScanStatus.Matched:
            Console.WriteLine($"MATCHED [{result.SignatureId}: {result.Category}] {result.Path}");
            break;
        case ScanStatus.NoMatch:
            Console.WriteLine($"NO_MATCH {result.Path}");
            break;
        case ScanStatus.Skipped:
            Console.WriteLine($"SKIPPED ({result.Message}) {result.Path}");
            break;
        case ScanStatus.Error:
        case ScanStatus.EngineUnavailable:
            Console.WriteLine($"ERROR {result.Path}: {result.Message}");
            break;
    }
}, cancellation.Token);
Console.WriteLine($"SUMMARY Matched={outcome.Matched} NoMatch={outcome.NoMatch} Skipped={outcome.Skipped} Errors={outcome.Errors + outcome.EngineUnavailable} Database={outcome.SignatureVersion}");
return outcome.ExitCode;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    Console.Error.WriteLine("Scan cancelled by user.");
    return 130;
}
finally
{
    Console.CancelKeyPress -= cancelHandler;
}

static int RunCustomCommand(string[] args, string usage)
{
    try
    {
        switch (args[0])
        {
            case "--custom-add" when args.Length is >= 5 and <= 7:
                CustomSignatureStore.Add(args[1], args[2], args[3], args[4],
                    args.Length >= 6 ? args[5] : null, args.Length == 7 ? args[6] : null);
                Console.WriteLine($"Added custom SHA-256 rule {args[2]}.");
                return 0;
            case "--custom-list" when args.Length == 2:
                foreach (var rule in CustomSignatureStore.List(args[1]))
                {
                    var value = rule.Pattern is null ? rule.Sha256 :
                        $"{rule.Pattern} (offset={rule.Offset?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "any"})";
                    Console.WriteLine($"{rule.Id} [{(rule.Enabled ? "enabled" : "disabled")}] {value} {rule.Name}");
                    if (!string.IsNullOrEmpty(rule.Description)) Console.WriteLine($"  Description: {rule.Description}");
                    if (!string.IsNullOrEmpty(rule.Source)) Console.WriteLine($"  Source: {rule.Source}");
                }
                return 0;
            case "--custom-enable" or "--custom-disable" when args.Length == 3:
                var enable = args[0] == "--custom-enable";
                CustomSignatureStore.SetEnabled(args[1], args[2], enable);
                Console.WriteLine($"{(enable ? "Enabled" : "Disabled")} custom SHA-256 rule {args[2]}.");
                return 0;
            case "--custom-edit" when args.Length is >= 5 and <= 7:
                CustomSignatureStore.Update(args[1], args[2], args[3], args[4],
                    args.Length >= 6 ? args[5] : null, args.Length == 7 ? args[6] : null);
                Console.WriteLine($"Updated custom SHA-256 rule {args[2]}.");
                return 0;
            case "--custom-add-pattern" or "--custom-edit-pattern" when args.Length is >= 6 and <= 8:
                var offset = CustomSignatureStore.ParsePatternOffset(args[4]);
                var description = args.Length >= 7 ? args[6] : null;
                var source = args.Length == 8 ? args[7] : null;
                if (args[0] == "--custom-add-pattern")
                    CustomSignatureStore.AddPattern(args[1], args[2], args[3], offset, args[5], description, source);
                else
                    CustomSignatureStore.UpdatePattern(args[1], args[2], args[3], offset, args[5], description, source);
                Console.WriteLine($"Saved custom byte-pattern rule {args[2]}.");
                return 0;
            case "--custom-delete" when args.Length == 3:
                CustomSignatureStore.Remove(args[1], args[2]);
                Console.WriteLine($"Deleted custom SHA-256 rule {args[2]}.");
                return 0;
            case "--custom-import" when args.Length == 3:
                Console.WriteLine($"Imported {CustomSignatureStore.Import(args[1], args[2])} custom SHA-256 rules.");
                return 0;
            case "--custom-export" when args.Length == 3:
                Console.WriteLine($"Exported {CustomSignatureStore.Export(args[1], args[2])} custom SHA-256 rules.");
                return 0;
            default:
                Console.Error.WriteLine(usage);
                return 2;
        }
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or NotSupportedException or ArgumentException)
    {
        Console.Error.WriteLine($"Custom signature database error: {ex.Message}");
        return 2;
    }
}
