using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniAV.Core;

namespace MiniAV.Engines.Hash;

public sealed class HashScanEngine : IScanEngine
{
    private readonly Dictionary<string, DemoSignature> signatures;
    private readonly (string Id, BinarySignaturePattern Pattern)[] patterns;
    public string SignatureVersion { get; }

    private HashScanEngine(string version, Dictionary<string, DemoSignature> signatures,
        (string Id, BinarySignaturePattern Pattern)[]? patterns = null)
    {
        SignatureVersion = version;
        this.signatures = signatures;
        this.patterns = patterns ?? [];
    }

    public static HashScanEngine Load(string databaseFile)
    {
        using var input = File.OpenRead(databaseFile);
        var db = JsonSerializer.Deserialize<SignatureDatabase>(input)
            ?? throw new InvalidDataException("Empty signature database.");
        if (db.Signatures is null)
            throw new InvalidDataException("Missing signatures.");
        var signatures = new Dictionary<string, DemoSignature>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in db.Signatures)
        {
            if (item.Sha256 is null || item.Sha256.Length != 64 || !item.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("Signature DB contains an invalid SHA-256.");
            signatures[item.Sha256] = item;
        }
        return new(db.Version, signatures);
    }

    public static HashScanEngine LoadCustom(string databaseFile)
    {
        var snapshot = CustomSignatureStore.Read(databaseFile);
        var signatures = new Dictionary<string, DemoSignature>(StringComparer.OrdinalIgnoreCase);
        var patterns = new List<(string, BinarySignaturePattern)>();
        foreach (var rule in snapshot.Rules)
        {
            if (!rule.Enabled) continue;
            if (rule.Pattern is not null)
                patterns.Add((rule.Id, BinarySignaturePattern.Parse(rule.Pattern, rule.Offset)));
            else
                signatures.Add(rule.Sha256!, new DemoSignature
                {
                    Id = rule.Id, Category = CustomSignatureStore.MatchCategory
                });
        }
        return new(snapshot.Version, signatures, patterns.ToArray());
    }

    public async ValueTask<ScanResult> ScanFileAsync(string file, long? maxFileBytes = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                return new(file, ScanStatus.Skipped, Message: "reparse point");
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 128 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (patterns.Length != 0)
                return await ScanPatternsAsync(file, stream, maxFileBytes, cancellationToken);
            string hash;
            if (maxFileBytes is long limit)
            {
                if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(maxFileBytes));
                // Read at most one byte beyond the limit to detect a growing file.
                using var incremental = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[128 * 1024];
                long total = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var remaining = limit - total;
                    var length = remaining >= buffer.Length ? buffer.Length : (int)(remaining + 1);
                    var read = await stream.ReadAsync(buffer.AsMemory(0, length), cancellationToken);
                    if (read == 0) break;
                    if (read > limit - total)
                        return new(file, ScanStatus.Error, Message: "file size limit exceeded");
                    incremental.AppendData(buffer, 0, read);
                    total += read;
                }
                hash = Convert.ToHexString(incremental.GetHashAndReset());
            }
            else
            {
                hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
            }
            return signatures.TryGetValue(hash, out var hit)
                ? new(file, ScanStatus.Matched, hit.Id, hit.Category)
                : new(file, ScanStatus.NoMatch);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new(file, ScanStatus.Error, Message: e.Message);
        }
    }

    private async Task<ScanResult> ScanPatternsAsync(string file, FileStream stream, long? maxFileBytes,
        CancellationToken token)
    {
        var limit = Math.Min(maxFileBytes ?? BinarySignaturePattern.MaxFileBytes, BinarySignaturePattern.MaxFileBytes);
        if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(maxFileBytes));
        if (stream.Length > limit)
            return new(file, ScanStatus.Error, Message: "file size limit exceeded for custom byte-pattern scan");

        const int chunkSize = 128 * 1024;
        var overlap = patterns.Max(item => item.Pattern.Length) - 1;
        var buffer = new byte[chunkSize + overlap];
        using var hash = signatures.Count > 0 ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
        long total = 0, budget = BinarySignaturePattern.MaxWork;
        int retained = 0, best = patterns.Length;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var request = (int)Math.Min(chunkSize, limit - total + 1);
            int read = await stream.ReadAsync(buffer.AsMemory(retained, request), token);
            if (read == 0) break;
            if (read > limit - total)
                return new(file, ScanStatus.Error, Message: "file size limit exceeded for custom byte-pattern scan");
            hash?.AppendData(buffer, retained, read);
            int available = retained + read;
            for (int i = 0; i < best; i++)
            {
                token.ThrowIfCancellationRequested();
                if (patterns[i].Pattern.MatchesNewBytes(buffer.AsSpan(0, available), total - retained,
                    total, ref budget, token))
                {
                    best = i;
                    break;
                }
            }
            retained = Math.Min(overlap, available);
            buffer.AsSpan(available - retained, retained).CopyTo(buffer);
            total += read;
        }
        if (hash is not null && signatures.TryGetValue(Convert.ToHexString(hash.GetHashAndReset()), out var hit))
            return new(file, ScanStatus.Matched, hit.Id, hit.Category);
        return best < patterns.Length
            ? new(file, ScanStatus.Matched, patterns[best].Id, CustomSignatureStore.MatchCategory)
            : new(file, ScanStatus.NoMatch);
    }

    private sealed class SignatureDatabase
    {
        [JsonPropertyName("version")] public string Version { get; set; } = "unknown";
        [JsonPropertyName("signatures")] public List<DemoSignature>? Signatures { get; set; }
    }
    private sealed class DemoSignature
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "Unknown";
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
        [JsonPropertyName("category")] public string Category { get; set; } = "DemoOnly";
    }
}
