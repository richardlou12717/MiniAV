using System.Globalization;

namespace MiniAV.Engines.Hash;

internal sealed class BinarySignaturePattern(byte?[] bytes, int anchor, long? offset, string canonical)
{
    internal const long MaxFileBytes = 32L * 1024 * 1024;
    internal const long MaxWork = 128L * 1024 * 1024;
    internal string Canonical { get; } = canonical;
    internal int Length => bytes.Length;

    internal static BinarySignaturePattern Parse(string text, long? offset)
    {
        if (text.Length > 256) throw new InvalidDataException("A byte pattern is at most 64 bytes.");
        var tokens = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is < 2 or > 64)
            throw new InvalidDataException("A byte pattern needs 2–64 space-separated bytes.");
        if (offset < 0 || offset > MaxFileBytes - tokens.Length)
            throw new InvalidDataException("Byte-pattern offset is outside the 32 MiB scan range.");

        var values = new byte?[tokens.Length];
        int first = -1, fixedBytes = 0;
        for (int i = 0; i < tokens.Length; i++)
        {
            if (tokens[i] == "??") continue;
            if (tokens[i].Length != 2 ||
                !byte.TryParse(tokens[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
                throw new InvalidDataException("Use two hex digits or ?? for each byte.");
            values[i] = value;
            tokens[i] = value.ToString("X2", CultureInfo.InvariantCulture);
            if (first < 0) first = i;
            fixedBytes++;
        }
        if (fixedBytes < 2) throw new InvalidDataException("A byte pattern needs at least two fixed bytes.");
        return new(values, first, offset, string.Join(' ', tokens));
    }

    internal bool MatchesNewBytes(ReadOnlySpan<byte> data, long startOfData,
        long previousEnd, ref long budget, CancellationToken token)
    {
        var first = Math.Max(startOfData, previousEnd - Length + 1);
        var last = startOfData + data.Length - Length;
        if (first > last) return false;
        if (offset is long fixedOffset)
            return fixedOffset >= first && fixedOffset <= last &&
                MatchesAt(data, (int)(fixedOffset - startOfData), ref budget);

        int start = (int)(first - startOfData);
        int end = (int)(last - startOfData);
        Charge(ref budget, end - start + 1);
        while (start <= end)
        {
            token.ThrowIfCancellationRequested();
            int next = data.Slice(start + anchor, end - start + 1).IndexOf(bytes[anchor]!.Value);
            if (next < 0) break;
            start += next;
            if (MatchesAt(data, start, ref budget)) return true;
            start++;
        }
        return false;
    }

    private bool MatchesAt(ReadOnlySpan<byte> data, int start, ref long budget)
    {
        Charge(ref budget, Length);
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] is byte expected && data[start + i] != expected) return false;
        }
        return true;
    }

    private static void Charge(ref long budget, int amount)
    {
        budget -= amount;
        if (budget < 0) throw new IOException("Custom byte-pattern work limit exceeded; scan incomplete.");
    }
}
