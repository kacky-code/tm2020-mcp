using Tm2020Mcp.Ghosts;
using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Ghosts;

public sealed class GhostPathTests
{
    private const int OtherCar = 0x0FF00000;

    private static GhostSample At(int timeMs, float x = 0, float y = 0, float z = 0, float speedKmh = 0) =>
        new(timeMs, new Vector3(x, y, z), speedKmh);

    private static GhostEntity Car(int marker, int sceneId, params GhostSample[] samples) =>
        new(IsCar: true, marker, sceneId, samples, []);

    [Fact]
    public void From_PicksTheCarOfTheFinishEventOwner_WhenTheRecordingHoldsSeveralFullCars()
    {
        var mine = Car(7, 7, At(0, x: 1), At(100, x: 2));
        var theirs = Car(9, 9, At(0, x: 50), At(100, x: 60), At(200, x: 70));
        var finishEvent = new GhostEntity(IsCar: false, 0, 7, [], [new GhostEvent(100, RaceTimeMs: 100)]);

        var path = GhostPath.From("uid", 100, [theirs, mine, finishEvent], []);

        Assert.Null(path.Unreadable);
        Assert.Equal([1f, 2f], path.Samples.Select(s => s.Position.X));
    }

    [Fact]
    public void From_IgnoresOtherCarsAndEntitiesThatAreNoCar_EvenWithMoreSamples()
    {
        var mine = Car(3, 3, At(0, x: 1), At(100, x: 2));
        var otherCar = Car(OtherCar, 4, At(0, x: 90), At(50, x: 91), At(100, x: 92));
        var notACar = new GhostEntity(IsCar: false, 5, 5, [At(0, x: 40), At(10, x: 41), At(20, x: 42), At(30, x: 43)], []);

        var path = GhostPath.From("uid", 100, [notACar, otherCar, mine], []);

        Assert.Equal([1f, 2f], path.Samples.Select(s => s.Position.X));
    }

    [Fact]
    public void From_JoinsACarSplitOverSeveralEntitiesByACarSwitchGate_InTimeOrder()
    {
        var beforeGate = Car(3, 3, At(0, x: 1), At(100, x: 2));
        var afterGate = Car(3, 8, At(200, x: 3), At(300, x: 4));

        var path = GhostPath.From("uid", 300, [afterGate, beforeGate], []);

        Assert.Equal([0, 100, 200, 300], path.Samples.Select(s => s.TimeMs));
        Assert.Equal([1f, 2f, 3f, 4f], path.Samples.Select(s => s.Position.X));
    }

    [Fact]
    public void From_MovesAServerAutosaveToRaceTime_AndCutsTheCountdownAndTheTail()
    {
        var car = Car(3, 3, At(1000, x: 0), At(2500, x: 1), At(3000, x: 2), At(4500, x: 3), At(5000, x: 4));
        var finishEvent = new GhostEntity(IsCar: false, 0, 3, [], [new GhostEvent(4500, RaceTimeMs: 2000)]);

        var path = GhostPath.From("uid", 2000, [car, finishEvent], []);

        Assert.Equal([0, 500, 2000], path.Samples.Select(s => s.TimeMs));
        Assert.Equal([1f, 2f, 3f], path.Samples.Select(s => s.Position.X));
    }

    [Fact]
    public void From_KeepsEverySampleOfAnUnfinishedRun()
    {
        var car = Car(3, 3, At(0, x: 1), At(100, x: 2), At(9000, x: 3));

        var path = GhostPath.From("uid", null, [car], []);

        Assert.Equal([0, 100, 9000], path.Samples.Select(s => s.TimeMs));
    }

    [Fact]
    public void From_SaysWhyWhenSeveralCarsAndNoFinishEventNameThePlayer()
    {
        var a = Car(3, 3, At(0), At(100));
        var b = Car(9, 9, At(0), At(100));

        var path = GhostPath.From("uid", 100, [a, b], []);

        Assert.Empty(path.Samples);
        Assert.Equal("The record data holds 2 cars and no finish event that names the player's.", path.Unreadable);
    }

    [Fact]
    public void From_SaysWhyWhenTheRecordingHoldsNoCar()
    {
        var path = GhostPath.From("uid", 100, [], []);

        Assert.Equal("The record data holds no car samples.", path.Unreadable);
    }

    [Fact]
    public void From_SaysWhenTheGhostHasNoRecordDataAtAll()
    {
        var path = GhostPath.From("uid", 100, null, []);

        Assert.Empty(path.Samples);
        Assert.Equal("The ghost has no record data.", path.Unreadable);
    }
}
