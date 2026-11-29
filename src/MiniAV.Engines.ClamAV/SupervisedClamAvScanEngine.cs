using System.ComponentModel;
using MiniAV.Core;

namespace MiniAV.Engines.ClamAV;

internal sealed class ClamWorkerCleanupException(Exception inner)
    : IOException("ClamAV Worker cleanup could not be confirmed.", inner);

/// <summary>Explicit Windows preview. One independently supervised Worker per file.</summary>
public sealed class SupervisedClamAvScanEngine : IScanEngine
{
    private readonly string worker;
    private readonly string executable;
    private readonly string? database;
    private readonly SemaphoreSlim launch = new(1, 1);
    private bool cleanupUnconfirmed;

    public static string BundledWorkerPath => Path.Combine(AppContext.BaseDirectory,
        "ClamAV.Worker", "MiniAV.ClamAV.Worker.exe");

    public string SignatureVersion => "ClamAV supervised preview (database version not verified)";

    public SupervisedClamAvScanEngine(string workerPath, string executablePath, string? databaseDirectory = null)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("The ClamAV Worker preview requires Windows.");
        if (!Path.IsPathFullyQualified(workerPath) || !File.Exists(workerPath) ||
            !Path.GetFileName(workerPath).Equals("MiniAV.ClamAV.Worker.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select an existing absolute MiniAV.ClamAV.Worker.exe path.", nameof(workerPath));
        if (!Path.IsPathFullyQualified(executablePath) ||
            !Path.GetFileName(executablePath).Equals("clamscan.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("An absolute clamscan.exe path is required.", nameof(executablePath));
        if (databaseDirectory is not null && !Path.IsPathFullyQualified(databaseDirectory))
            throw new ArgumentException("Database directory must be absolute.", nameof(databaseDirectory));
        worker = Path.GetFullPath(workerPath);
        executable = Path.GetFullPath(executablePath);
        database = databaseDirectory is null ? null : Path.GetFullPath(databaseDirectory);
    }

    public async ValueTask<ScanResult> ScanFileAsync(string file, long? maxFileBytes = null,
        CancellationToken cancellationToken = default)
    {
        await launch.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (cleanupUnconfirmed)
                return new(file, ScanStatus.Error, Message: "ClamAV Worker launches are disabled after unconfirmed cleanup.");
            var target = Path.GetFullPath(file);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(15));
            var directory = Directory.CreateTempSubdirectory("miniav-clam-worker-");
            var resultPath = Path.Combine(directory.FullName, "result.json");
            Exception? operationFailure = null;
            try
            {
                var limit = maxFileBytes?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-";
                var args = new List<string> { "--scan", resultPath, executable, target, limit };
                if (database is not null) args.Add(database);
                var exit = await WindowsSuspendedLauncher.RunWorkerWithoutPipesAsync(worker, args, deadline.Token)
                    .ConfigureAwait(false);
                deadline.Token.ThrowIfCancellationRequested();
                if (exit != 0)
                    return new(target, ScanStatus.Error, Message: $"ClamAV Worker exited with code {exit}; scan incomplete.");
                return await ClamWorkerProtocol.ReadAsync(resultPath, target, deadline.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                operationFailure = ex;
                throw;
            }
            finally
            {
                try
                {
                    File.Delete(resultPath);
                    directory.Delete();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new ClamWorkerCleanupException(operationFailure is null ? ex :
                        new AggregateException(operationFailure, ex));
                }
            }
        }
        catch (ClamWorkerCleanupException ex)
        {
            cleanupUnconfirmed = true;
            System.Diagnostics.Trace.TraceError(ex.ToString());
            return new(file, ScanStatus.Error, Message: ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException)
        {
            return new(file, ScanStatus.Error, Message: "ClamAV Worker timed out; scan incomplete.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception
            or ArgumentException or NotSupportedException)
        {
            return new(file, ScanStatus.Error, Message: ex.Message);
        }
        finally { launch.Release(); }
    }
}
