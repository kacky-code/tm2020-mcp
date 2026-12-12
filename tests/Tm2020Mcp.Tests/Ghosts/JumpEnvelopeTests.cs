using Tm2020Mcp.Ghosts;
using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Ghosts;

public sealed class JumpEnvelopeTests
{
    private static Flight Jump(
        float gap,
        float drop = 5,
        float speedKmh = 200,
        int airtimeMs = 800,
        double? gravity = 25,
        FlightEnd end = FlightEnd.Landed,
        bool free = true) =>
        new(
            TakeoffMs: 1000,
            LandingMs: 1000 + airtimeMs,
            Takeoff: new Vector3(0, 100, 0),
            Landing: new Vector3(gap, 100 - drop, 0),
            ApexY: 101,
            TakeoffSpeedKmh: speedKmh,
            TakeoffVelocity: default,
            GravityMs2: gravity,
            End: end,
            Free: free);

    private static EnvelopeFlight On(string edition, Flight flight) => new("uid", edition, flight);

    [Fact]
    public void Build_CountsOnlyFreeLandedOpenAirJumps_OfAtLeastTheMinimumAirtime()
    {
        EnvelopeFlight[] flights =
        [
            On("KR1", Jump(30)),
            On("KR1", Jump(30, gravity: 3)),
            On("KR1", Jump(30, gravity: 39)),
            On("KR1", Jump(30, end: FlightEnd.Respawned)),
            On("KR1", Jump(30, free: false)),
            On("KR1", Jump(30, airtimeMs: 200)),
            On("KR1", Jump(30, gravity: null)),
        ];

        var envelope = JumpEnvelope.Build(flights, minAirtimeMs: 300);

        Assert.Equal(7, envelope.Flights);
        Assert.Equal(1, envelope.Jumps);
    }

    [Fact]
    public void Build_GivesTheReachPerTakeoffSpeed_AsMedianNinetiethPercentileAndLongestGap()
    {
        EnvelopeFlight[] flights =
        [
            .. Enumerable.Range(1, 10).Select(i => On("KR1", Jump(gap: i * 10, speedKmh: 120))),
            On("KR2", Jump(gap: 200, speedKmh: 260)),
        ];

        var envelope = JumpEnvelope.Build(flights, minAirtimeMs: 300, speedBinKmh: 50);

        var slow = Assert.Single(envelope.ReachBySpeed, b => b.FromKmh == 100);
        Assert.Equal(150, slow.ToKmh);
        Assert.Equal(10, slow.Count);
        Assert.Equal(50f, slow.Gap.P50);
        Assert.Equal(90f, slow.Gap.P90);
        Assert.Equal(100f, slow.Gap.Max);
        Assert.Equal(200f, Assert.Single(envelope.ReachBySpeed, b => b.FromKmh == 250).Gap.Max);
    }

    [Fact]
    public void Build_CountsJumpsPerEdition_AndKeepsMapsOutsideTheManifestApart()
    {
        EnvelopeFlight[] flights = [On("KR1", Jump(10)), On("KR1", Jump(20)), new("other", null, Jump(30))];

        var envelope = JumpEnvelope.Build(flights, minAirtimeMs: 300);

        Assert.Equal(2, envelope.JumpsByEdition["KR1"]);
        Assert.Equal(1, envelope.JumpsByEdition["other"]);
    }

    [Fact]
    public void Build_ReportsNoDistribution_WhenNothingQualifies()
    {
        var envelope = JumpEnvelope.Build([On("KR1", Jump(30, free: false))], minAirtimeMs: 300);

        Assert.Equal(0, envelope.Jumps);
        Assert.Null(envelope.Gap);
        Assert.Empty(envelope.ReachBySpeed);
    }
}
