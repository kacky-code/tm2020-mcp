using Tm2020Mcp.Ghosts;
using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Ghosts;

public sealed class FlightTests
{
    private const float Gravity = 40f;

    private static GhostSample Ground(int timeMs, float x, float y, float speedKmh = 180) =>
        new(timeMs, new Vector3(x, y, 0), speedKmh, Grounded: true);

    /// <summary>A free flight from (x0, y0) at vx and vy (m/s), sampled every 50 ms.</summary>
    private static IEnumerable<GhostSample> Air(int fromMs, int toMs, float x0, float y0, float vx, float vy, float gravity = Gravity)
    {
        for (var t = fromMs; t <= toMs; t += 50)
        {
            var s = (t - fromMs) / 1000f;
            yield return new GhostSample(
                t,
                new Vector3(x0 + vx * s, y0 + vy * s - gravity / 2 * s * s, 0),
                vx * 3.6f,
                Velocity: new Vector3(vx, vy - gravity * s, 0),
                Grounded: false);
        }
    }

    private static GhostPath Path(IEnumerable<GhostSample> samples, params int[] respawns) =>
        new("uid", 2000, samples.ToArray(), respawns, null);

    [Fact]
    public void Find_MeasuresAFreeFlightFromTheLastGroundedToTheFirstGroundedSample()
    {
        var air = Air(1050, 1950, x0: 50, y0: 100, vx: 50, vy: 10).ToArray();
        var landing = air[^1].Position;
        var path = Path([Ground(1000, 47.5f, 100), .. air, Ground(2000, landing.X + 2.5f, landing.Y)]);

        var flight = Assert.Single(Flights.Find(path));

        Assert.Equal(1000, flight.TakeoffMs);
        Assert.Equal(2000, flight.LandingMs);
        Assert.Equal(FlightEnd.Landed, flight.End);
        Assert.True(flight.Free);
        Assert.Equal(50f, flight.Gap, 0.5f);
        Assert.Equal(100f - landing.Y, flight.Drop, 0.01f);
        Assert.Equal(10f * 10f / (2 * Gravity), flight.Rise, 0.2f);
        Assert.Equal(180f, flight.TakeoffSpeedKmh);
        Assert.Equal(Gravity, flight.GravityMs2!.Value, 0.5);
    }

    [Fact]
    public void Find_EndsAFlightAtARespawn_AndDoesNotCallItLanded()
    {
        var path = Path([Ground(1000, 0, 100), .. Air(1050, 1500, 0, 100, 50, 0), Ground(1550, 900, 300)], 1300);

        Assert.Equal(FlightEnd.Respawned, Assert.Single(Flights.Find(path)).End);
    }

    [Fact]
    public void Find_EndsAFlightAtATeleport_AndDoesNotCallItLanded()
    {
        GhostSample[] air = [.. Air(1050, 1500, 0, 100, 50, 0)];
        air[5] = air[5] with { Position = air[5].Position with { X = air[5].Position.X + 400 } };

        var path = Path([Ground(1000, 0, 100), .. air, Ground(1550, 427.5f, 96)]);

        Assert.Equal(FlightEnd.Teleported, Assert.Single(Flights.Find(path)).End);
    }

    [Fact]
    public void Find_SaysTheRunEndedWhenTheCarIsStillInTheAir()
    {
        var path = Path([Ground(1000, 0, 100), .. Air(1050, 1500, 0, 100, 50, 0)]);

        var flight = Assert.Single(Flights.Find(path));
        Assert.Equal(FlightEnd.RunEnded, flight.End);
        Assert.Equal(1500, flight.LandingMs);
    }

    [Fact]
    public void Find_CallsAFlightNotFree_WhenTheCarTouchesWithItsTop_IsBoosted_OrRunsInSlowMotion()
    {
        GhostSample[] Altered(Func<GhostSample, GhostSample> change) =>
            [Ground(1000, 0, 100), .. Air(1050, 1500, 0, 100, 50, 0).Select((s, i) => i == 3 ? change(s) : s), Ground(1550, 27.5f, 96)];

        var top = Flights.Find(Path(Altered(s => s with { TopContact = true })));
        var boost = Flights.Find(Path(Altered(s => s with { Boosted = true })));
        var slow = Flights.Find(Path(Altered(s => s with { TimeCoef = 0.5f })));

        Assert.False(Assert.Single(top).Free);
        Assert.False(Assert.Single(boost).Free);
        Assert.False(Assert.Single(slow).Free);
    }

    [Fact]
    public void Find_FitsNoGravity_ToAFlightOfFewerThanFourSamples()
    {
        var path = Path([Ground(1000, 0, 100), .. Air(1050, 1150, 0, 100, 50, 0), Ground(1200, 10, 99)]);

        Assert.Null(Assert.Single(Flights.Find(path)).GravityMs2);
    }

    [Fact]
    public void Find_ReturnsNoFlight_ForARunThatNeverLeavesTheGround()
    {
        var path = Path([Ground(0, 0, 9), Ground(50, 2, 9), Ground(100, 4, 9)]);

        Assert.Empty(Flights.Find(path));
    }
}
