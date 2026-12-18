using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Eits.Core;

/// <summary>Optional bidirectional link profile for seeded, offline timing probes.</summary>
public sealed record LinkTimingProfile(int DelayMs, int JitterMs, int LossBasisPoints)
{
    [JsonIgnore]
    public bool IsValid => DelayMs is >= 0 and <= 60000 && JitterMs >= 0 && JitterMs <= DelayMs &&
        LossBasisPoints is >= 0 and <= 10000;
}

// Probe-local virtual time: no wait, wall-clock reads, shared random state, or mutation of the lab.
// Jitter is uniform within the configured integer range. A lost frame is dropped before propagation.
internal sealed class LinkTimingProbe(LabState lab, uint seed)
{
    readonly Dictionary<Guid, LinkTimingProfile> profiles = lab.Links.Where(l => l.Timing?.IsValid == true)
        .ToDictionary(l => l.Id, l => l.Timing!);
    uint ordinal;
    public long ElapsedMs { get; private set; }

    public (bool Dropped, int DelayMs, long ElapsedMs)? Cross(Guid cableId)
    {
        uint crossing = ordinal++;
        if (!profiles.TryGetValue(cableId,out var profile)) return null;
        Span<byte> key = stackalloc byte[24];
        cableId.TryWriteBytes(key);
        BinaryPrimitives.WriteUInt32LittleEndian(key[16..],seed);
        BinaryPrimitives.WriteUInt32LittleEndian(key[20..],crossing);
        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(key,digest);
        if (BinaryPrimitives.ReadUInt32LittleEndian(digest) % 10000 < profile.LossBasisPoints)
            return (true,0,ElapsedMs);
        int jitter = (int)(BinaryPrimitives.ReadUInt32LittleEndian(digest[4..]) % (uint)(2 * profile.JitterMs + 1)) - profile.JitterMs;
        int delay = profile.DelayMs + jitter;
        ElapsedMs += delay;
        return (false,delay,ElapsedMs);
    }
}
