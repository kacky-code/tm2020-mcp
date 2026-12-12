namespace Tm2020Mcp.Ghosts;

/// <summary>One flight with the map it was driven on. <paramref name="Edition"/> is null off the manifest.</summary>
public sealed record EnvelopeFlight(string MapUid, string? Edition, Flight Flight);

/// <summary>Nearest-rank percentiles of one measure.</summary>
public sealed record Distribution(int Count, float P10, float P50, float P90, float Max)
{
    public static Distribution? Of(IEnumerable<float> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
            return null;

        float Rank(double p) => sorted[Math.Max(0, (int)Math.Ceiling(p * sorted.Length) - 1)];
        return new Distribution(sorted.Length, Rank(0.1), Rank(0.5), Rank(0.9), sorted[^1]);
    }
}

/// <summary>How far people jumped from takeoff speeds in [FromKmh, ToKmh).</summary>
public sealed record ReachBin(int FromKmh, int ToKmh, int Count, Distribution Gap, Distribution Drop);

/// <summary>What humans actually land. Only free, landed, open-air jumps count; see <see cref="JumpEnvelope"/>.</summary>
public sealed record JumpEnvelopeSummary(
    int Flights,
    int Jumps,
    Distribution? Gap,
    Distribution? Drop,
    Distribution? Rise,
    Distribution? AirtimeMs,
    Distribution? TakeoffKmh,
    IReadOnlyList<ReachBin> ReachBySpeed,
    IReadOnlyDictionary<string, int> JumpsByEdition);

/// <summary>
/// The measured stand-in for a car model: distributions of the jumps humans landed. A jump counts
/// when its flight was free, ended on the ground, lasted at least the minimum airtime, and followed
/// open-air gravity. Water, the rarer heavy regime, boosts and ceiling rides follow other physics and
/// would blur the envelope, so they stay out.
/// </summary>
public static class JumpEnvelope
{
    /// <summary>
    /// Open-air gravity band. Free flights on nearly every map fit 24.5 to 25.3 m/s² (490 human ghosts,
    /// 48 maps, 2026-12-12); the band leaves room for fit noise and excludes water (2 to 7) and the
    /// heavy regime (37 to 40).
    /// </summary>
    public const double OpenAirGravityLow = 22;
    public const double OpenAirGravityHigh = 28;

    public const string OffManifest = "other";

    public static JumpEnvelopeSummary Build(IReadOnlyList<EnvelopeFlight> flights, int minAirtimeMs = 300, int speedBinKmh = 50)
    {
        var jumps = flights.Where(f => IsJump(f.Flight, minAirtimeMs)).ToArray();

        var reach = jumps
            .GroupBy(j => (int)(j.Flight.TakeoffSpeedKmh / speedBinKmh) * speedBinKmh)
            .OrderBy(g => g.Key)
            .Select(g => new ReachBin(
                g.Key,
                g.Key + speedBinKmh,
                g.Count(),
                Distribution.Of(g.Select(j => j.Flight.Gap))!,
                Distribution.Of(g.Select(j => j.Flight.Drop))!))
            .ToArray();

        return new JumpEnvelopeSummary(
            flights.Count,
            jumps.Length,
            Distribution.Of(jumps.Select(j => j.Flight.Gap)),
            Distribution.Of(jumps.Select(j => j.Flight.Drop)),
            Distribution.Of(jumps.Select(j => j.Flight.Rise)),
            Distribution.Of(jumps.Select(j => (float)j.Flight.AirtimeMs)),
            Distribution.Of(jumps.Select(j => j.Flight.TakeoffSpeedKmh)),
            reach,
            jumps.GroupBy(j => j.Edition ?? OffManifest).ToDictionary(g => g.Key, g => g.Count()));
    }

    private static bool IsJump(Flight flight, int minAirtimeMs) =>
        flight.Free
        && flight.End == FlightEnd.Landed
        && flight.AirtimeMs >= minAirtimeMs
        && flight.GravityMs2 is >= OpenAirGravityLow and <= OpenAirGravityHigh;
}
