using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniAV.Engines.Hash;

public sealed record CustomSignatureRule(
    string Id, string? Sha256, string Name, string? Description, string? Source,
    [property: JsonRequired] bool Enabled, DateTimeOffset CreatedUtc, DateTimeOffset UpdatedUtc,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Pattern = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Offset = null)
{
    [JsonIgnore] public string Kind => Pattern is null ? "SHA-256" : "Byte pattern";
    [JsonIgnore] public string Value => Pattern ?? Sha256 ?? "";
}

public static class CustomSignatureStore
{
    private const int HashFormat = 1, PatternFormat = 2, MaxPatterns = 32;
    private const int MaxRules = 1000;
    private const int MaxBytes = 1024 * 1024;
    public const string MatchCategory = "Custom Signature Match";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private sealed record Database(int FormatVersion, List<CustomSignatureRule> Rules);
    internal sealed record Snapshot(string Version, IReadOnlyList<CustomSignatureRule> Rules);

    public static IReadOnlyList<CustomSignatureRule> List(string path) => Read(path).Rules;

    public static void Add(string path, string id, string sha256, string name,
        string? description = null, string? source = null)
    {
        var now = DateTimeOffset.UtcNow;
        var rule = new CustomSignatureRule(id, sha256, name,
            description, source, true, now, now);
        ValidateRule(rule);
        Edit(path, create: true, rules => rules.Add(rule with { Sha256 = sha256.ToUpperInvariant() }));
    }

    public static void SetEnabled(string path, string id, bool enabled)
    {
        Edit(path, create: false, rules =>
        {
            var index = FindRule(rules, id);
            var rule = rules[index];
            if (rule.Enabled != enabled)
            {
                rules[index] = rule with { Enabled = enabled, UpdatedUtc = UpdatedAt(rule) };
            }
        });
    }

    public static void Update(string path, string id, string sha256, string name,
        string? description = null, string? source = null)
    {
        Edit(path, create: false, rules =>
        {
            var index = FindRule(rules, id);
            var previous = rules[index];
            if (previous.Pattern is not null) throw new InvalidDataException("Use the byte-pattern editor for this rule.");
            var rule = previous with
            {
                Sha256 = sha256,
                Pattern = null,
                Offset = null,
                Name = name,
                Description = description is null ? previous.Description : WithoutEmpty(description),
                Source = source is null ? previous.Source : WithoutEmpty(source)
            };
            ValidateRule(rule);
            rule = rule with { Sha256 = sha256.ToUpperInvariant() };
            if (rule != previous)
                rules[index] = rule with { UpdatedUtc = UpdatedAt(previous) };
        });
    }

    public static long? ParsePatternOffset(string text)
    {
        if (text.Equals("any", StringComparison.OrdinalIgnoreCase)) return null;
        if (long.TryParse(text, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var offset))
            return offset;
        throw new InvalidDataException("Use a zero-based decimal byte offset or 'any'.");
    }

    public static void AddPattern(string path, string id, string pattern, long? offset, string name,
        string? description = null, string? source = null)
    {
        var now = DateTimeOffset.UtcNow;
        var rule = new CustomSignatureRule(id, null, name, description, source, true, now, now,
            BinarySignaturePattern.Parse(pattern, offset).Canonical, offset);
        Edit(path, create: true, rules => rules.Add(rule));
    }

    public static void UpdatePattern(string path, string id, string pattern, long? offset, string name,
        string? description = null, string? source = null)
    {
        var canonical = BinarySignaturePattern.Parse(pattern, offset).Canonical;
        Edit(path, create: false, rules =>
        {
            var index = FindRule(rules, id);
            var old = rules[index];
            if (old.Pattern is null) throw new InvalidDataException("Use the SHA-256 editor for this rule.");
            var rule = old with
            {
                Pattern = canonical, Offset = offset, Name = name,
                Description = description is null ? old.Description : WithoutEmpty(description),
                Source = source is null ? old.Source : WithoutEmpty(source)
            };
            if (rule != old) rules[index] = rule with { UpdatedUtc = UpdatedAt(old) };
        });
    }

    public static void Remove(string path, string id) =>
        Edit(path, create: false, rules => rules.RemoveAt(FindRule(rules, id)));

    public static int Import(string path, string sourcePath)
    {
        var incoming = Read(sourcePath).Rules;
        Edit(path, create: true, rules => rules.AddRange(incoming));
        return incoming.Count;
    }

    public static int Export(string path, string destinationPath)
    {
        var snapshot = Read(path);
        Save(Path.GetFullPath(destinationPath), snapshot.Rules, overwrite: false);
        return snapshot.Rules.Count;
    }

    private static string? WithoutEmpty(string value) => value.Length == 0 ? null : value;

    private static int FindRule(List<CustomSignatureRule> rules, string id)
    {
        var index = rules.FindIndex(rule => StringComparer.OrdinalIgnoreCase.Equals(rule.Id, id));
        return index >= 0 ? index : throw new InvalidDataException($"Custom signature ID '{id}' was not found.");
    }

    private static DateTimeOffset UpdatedAt(CustomSignatureRule rule)
    {
        var now = DateTimeOffset.UtcNow;
        return now > rule.UpdatedUtc ? now : rule.UpdatedUtc;
    }

    private static void Edit(string path, bool create, Action<List<CustomSignatureRule>> edit)
    {
        path = Path.GetFullPath(path);
        // The sidecar lock coordinates writes without locking readers to the old snapshot.
        using var writer = new FileStream(path + ".lock", FileMode.OpenOrCreate,
            FileAccess.Write, FileShare.None);
        List<CustomSignatureRule> rules;
        try { rules = Read(path).Rules.ToList(); }
        catch (FileNotFoundException) when (create) { rules = []; }
        edit(rules);
        ValidateRules(rules);
        Save(path, rules, overwrite: true);
    }

    private static void Save(string path, IReadOnlyList<CustomSignatureRule> rules, bool overwrite)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Database(rules.Any(rule => rule.Pattern is not null) ? PatternFormat : HashFormat, rules.ToList()), JsonOptions);
        if (bytes.Length > MaxBytes)
            throw new InvalidDataException("The custom signature database exceeds 1 MiB.");
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".miniav-{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(bytes);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }

    internal static Snapshot Read(string path)
    {
        using var input = new FileStream(path, FileMode.Open,
            FileAccess.Read, FileShare.Read | FileShare.Delete);
        var bytes = new byte[MaxBytes + 1];
        var count = input.ReadAtLeast(bytes, bytes.Length, false);
        if (count > MaxBytes)
            throw new InvalidDataException("The custom signature database exceeds 1 MiB.");
        var content = bytes.AsSpan(0, count);
        var database = JsonSerializer.Deserialize<Database>(content, JsonOptions);
        if (database is null || database.FormatVersion is not (HashFormat or PatternFormat) || database.Rules is null)
            throw new InvalidDataException("Unsupported or missing custom signature database format.");
        ValidateRules(database.Rules);
        if (database.FormatVersion == HashFormat && database.Rules.Any(rule => rule.Pattern is not null))
            throw new InvalidDataException("Byte patterns require format version 2.");
        var revision = Convert.ToHexString(SHA256.HashData(content))[..12];
        var label = database.FormatVersion == HashFormat ? "Custom SHA-256" : "Custom signatures";
        return new Snapshot($"{label} v{database.FormatVersion} ({revision})", database.Rules.AsReadOnly());
    }

    private static void ValidateRules(List<CustomSignatureRule> rules)
    {
        if (rules.Count > MaxRules)
            throw new InvalidDataException("A custom signature database supports at most 1000 rules.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var patterns = new HashSet<(string, long?)>();
        foreach (var rule in rules)
        {
            var pattern = ValidateRule(rule);
            if (!ids.Add(rule.Id)) throw new InvalidDataException($"Duplicate custom signature ID '{rule.Id}'.");
            if (pattern is null)
            {
                if (!hashes.Add(rule.Sha256!)) throw new InvalidDataException("Duplicate custom SHA-256 digest.");
            }
            else
            {
                if (!patterns.Add((pattern.Canonical, rule.Offset)))
                    throw new InvalidDataException("Duplicate custom byte pattern and offset.");
                if (patterns.Count > MaxPatterns)
                    throw new InvalidDataException($"A database supports at most {MaxPatterns} byte patterns.");
            }
        }
    }

    private static BinarySignaturePattern? ValidateRule(CustomSignatureRule? rule)
    {
        if (rule is null || string.IsNullOrEmpty(rule.Id) || rule.Id.Length > 64 ||
            !rule.Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'))
            throw new InvalidDataException("Rule IDs need 1–64 ASCII letters, digits, periods, hyphens or underscores.");
        BinarySignaturePattern? pattern = null;
        if (rule.Pattern is not null)
        {
            if (rule.Sha256 is not null) throw new InvalidDataException("A pattern cannot have a SHA-256 digest.");
            pattern = BinarySignaturePattern.Parse(rule.Pattern, rule.Offset);
        }
        else if (rule.Offset is not null || rule.Sha256 is null ||
            rule.Sha256.Length != 64 || !rule.Sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("A custom SHA-256 digest needs exactly 64 hexadecimal characters and no offset.");
        if (string.IsNullOrWhiteSpace(rule.Name) || rule.Name.Length > 128 || rule.Name.Any(char.IsControl) ||
            rule.Description is { Length: > 512 } || rule.Description?.Any(char.IsControl) == true ||
            rule.Source is { Length: > 256 } || rule.Source?.Any(char.IsControl) == true)
            throw new InvalidDataException("Invalid custom signature name, description or source.");
        if (rule.CreatedUtc == default || rule.UpdatedUtc < rule.CreatedUtc)
            throw new InvalidDataException("Invalid custom signature timestamps.");
        return pattern;
    }
}
