using System.Text.Json;
using System.Text.Json.Serialization;
using MiniAV.Core;

namespace MiniAV.Engines.ClamAV;

internal static class ClamWorkerProtocol
{
    private const int Version = 1;
    private const int MaxPacketBytes = 48 * 1024;
    private const int MaxFieldLength = 2048;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 4,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private sealed record Packet(int? Version, ScanStatus? Status, string? SignatureId,
        string? Category, string? Message);

    internal static async Task WriteAsync(string path, ScanResult result)
    {
        var packet = new Packet(Version, result.Status, result.SignatureId, result.Category,
            result.Message is { Length: > MaxFieldLength } message ? message[..MaxFieldLength] : result.Message);
        Validate(packet);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(packet, JsonOptions);
        if (bytes.Length > MaxPacketBytes)
            throw new InvalidDataException("ClamAV Worker result exceeds the protocol size limit.");
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await stream.WriteAsync(bytes).ConfigureAwait(false);
    }

    internal static async Task<ScanResult> ReadAsync(string path, string target, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, bufferSize: 4096, useAsync: true);
        var bytes = new byte[MaxPacketBytes + 1];
        var length = await stream.ReadAtLeastAsync(bytes, bytes.Length, false, token).ConfigureAwait(false);
        if (length == 0 || length > MaxPacketBytes)
            throw new InvalidDataException("Invalid ClamAV Worker result size.");
        Packet? packet;
        try
        {
            packet = JsonSerializer.Deserialize<Packet>(bytes.AsSpan(0, length), JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Malformed ClamAV Worker result.", ex);
        }
        if (packet is null)
            throw new InvalidDataException("Missing ClamAV Worker result.");
        var status = Validate(packet);
        return new ScanResult(target, status, packet.SignatureId, packet.Category, packet.Message);
    }

    private static ScanStatus Validate(Packet packet)
    {
        if (packet.Version != Version || packet.Status is not ScanStatus status || !Enum.IsDefined(status) ||
            packet.SignatureId is { Length: > MaxFieldLength } ||
            packet.Category is { Length: > MaxFieldLength } ||
            packet.Message is { Length: > MaxFieldLength } ||
            (status == ScanStatus.Matched
                ? string.IsNullOrWhiteSpace(packet.SignatureId) || string.IsNullOrWhiteSpace(packet.Category)
                : packet.SignatureId is not null || packet.Category is not null))
            throw new InvalidDataException("Invalid ClamAV Worker result fields.");
        return status;
    }
}
