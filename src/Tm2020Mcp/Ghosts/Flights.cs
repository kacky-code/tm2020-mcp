using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Ghosts;

/// <summary>How a flight ended.</summary>
public enum FlightEnd
{
    /// <summary>The car touched the ground again.</summary>
    Landed,

    /// <summary>The player respawned while in the air.</summary>
    Respawned,

    /// <summary>The car moved far faster than its speed allows: a teleport or an unseen respawn.</summary>
    Teleported,

    /// <summary>The run ended with the car still in the air.</summary>
    RunEnded,
}

/// <summary>
/// One stretch without ground contact. Takeoff is the last grounded sample before it, landing the
/// first grounded sample after it (or the last sample when it did not land). Distances are metres.
/// </summary>
/// <param name="Free">
/// No top contact, no reactor boost and no slow motion during the flight. Only a free flight follows
/// gravity alone, so only free flights describe what a jump can reach.
/// </param>
/// <param name="GravityMs2">
/// The downward acceleration fitted to the flight's heights, or null with fewer than four air
/// samples. It tells the regime apart: about 25 m/s² for free flight in open air, a few m/s² in water,
/// and a rarer 37 to 40 m/s² (measured on 490 human ghosts, 48 maps, 2026-12-12).
/// </param>
public sealed record Flight(
    int TakeoffMs,
    int LandingMs,
    Vector3 Takeoff,
    Vector3 Landing,
    float ApexY,
    float TakeoffSpeedKmh,
    Vector3 TakeoffVelocity,
    double? GravityMs2,
    FlightEnd End,
    bool Free)
{
    public int AirtimeMs => LandingMs - TakeoffMs;

    /// <summary>Horizontal distance from takeoff to landing.</summary>
    public float Gap => MathF.Sqrt(Square(Landing.X - Takeoff.X) + Square(Landing.Z - Takeoff.Z));

    /// <summary>Height lost from takeoff to landing; negative when the car landed higher.</summary>
    public float Drop => Takeoff.Y - Landing.Y;

    /// <summary>Height gained above the takeoff at the highest point.</summary>
    public float Rise => ApexY - Takeoff.Y;

    private static float Square(float v) => v * v;
}

/// <summary>Finds the flights in a ghost's car path.</summary>
public static class Flights
{
    /// <summary>
    /// A position jump this far above the reported speed is a respawn or a teleport, not driving.
    /// The same threshold KackyGG map-tool uses for its anticheat path check.
    /// </summary>
    private const double TeleportExcessKmh = 50;

    private const int MinSamplesForGravity = 4;

    public static IReadOnlyList<Flight> Find(GhostPath path)
    {
        var samples = path.Samples;
        var flights = new List<Flight>();
        var i = 0;
        while (i < samples.Count)
        {
            if (samples[i].Grounded)
            {
                i++;
                continue;
            }

            var first = i;
            while (i < samples.Count && !samples[i].Grounded)
                i++;

            flights.Add(Measure(samples, first, i, path.RespawnTimesMs));
        }

        return flights;
    }

    /// <summary>Measures the air samples in [first, end).</summary>
    private static Flight Measure(IReadOnlyList<GhostSample> samples, int first, int end, IReadOnlyList<int> respawns)
    {
        var takeoff = samples[first > 0 ? first - 1 : first];
        var landed = end < samples.Count;
        var landing = landed ? samples[end] : samples[end - 1];
        var air = samples.Skip(first).Take(end - first).ToArray();

        var flightEnd = respawns.Any(t => t > takeoff.TimeMs && t <= landing.TimeMs) ? FlightEnd.Respawned
            : Teleports(takeoff, air, landed ? landing : null) ? FlightEnd.Teleported
            : landed ? FlightEnd.Landed
            : FlightEnd.RunEnded;

        return new Flight(
            takeoff.TimeMs,
            landing.TimeMs,
            takeoff.Position,
            landing.Position,
            air.Max(s => s.Position.Y),
            takeoff.SpeedKmh,
            takeoff.Velocity,
            FitGravity(air),
            flightEnd,
            Free: air.All(s => !s.TopContact && !s.Boosted && s.TimeCoef >= 1f));
    }

    private static bool Teleports(GhostSample takeoff, GhostSample[] air, GhostSample? landing)
    {
        GhostSample[] chain = [takeoff, .. air, .. landing is { } l ? [l] : Array.Empty<GhostSample>()];
        for (var k = 1; k < chain.Length; k++)
        {
            var seconds = (chain[k].TimeMs - chain[k - 1].TimeMs) / 1000.0;
            if (seconds <= 0)
                continue;

            var a = chain[k - 1].Position;
            var b = chain[k].Position;
            var metres = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2) + Math.Pow(b.Z - a.Z, 2));
            if (metres / seconds * 3.6 - Math.Max(chain[k].SpeedKmh, chain[k - 1].SpeedKmh) > TeleportExcessKmh)
                return true;
        }

        return false;
    }

    /// <summary>Least-squares parabola y = a t² + b t + c over the air samples; gravity is -2a.</summary>
    private static double? FitGravity(GhostSample[] air)
    {
        if (air.Length < MinSamplesForGravity)
            return null;

        var t = air.Select(s => (s.TimeMs - air[0].TimeMs) / 1000.0).ToArray();
        var y = air.Select(s => (double)s.Position.Y).ToArray();
        double s0 = t.Length, s1 = t.Sum(), s2 = t.Sum(v => v * v), s3 = t.Sum(v => v * v * v), s4 = t.Sum(v => v * v * v * v);
        double y0 = y.Sum(), y1 = t.Zip(y, (a, b) => a * b).Sum(), y2 = t.Zip(y, (a, b) => a * a * b).Sum();

        var det = Det(s4, s3, s2, s3, s2, s1, s2, s1, s0);
        if (Math.Abs(det) < 1e-12)
            return null;

        return -2 * Det(y2, s3, s2, y1, s2, s1, y0, s1, s0) / det;
    }

    private static double Det(double a, double b, double c, double d, double e, double f, double g, double h, double i) =>
        a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
}
