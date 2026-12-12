using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class MapStructureTests
{
    private static MapBlock FreeWaypoint(string tag, float x, float y, float z) =>
        new("Gate", -1, 0, -1, "", IsFree: true, Position: new Vector3(x, y, z), Waypoint: tag);

    [Fact]
    public void AFinishGateBuiltFromSeveralPieces_IsOneFinish()
    {
        var map = TestMaps.Map(blocks:
        [
            FreeWaypoint("Spawn", 800, 300, 400),
            FreeWaypoint("Goal", 676, 267, 352),
            FreeWaypoint("Goal", 684, 267, 352),
            FreeWaypoint("Goal", 692, 267, 352),
            FreeWaypoint("Goal", 700, 267, 352),
        ]);

        var structure = MapStructure.Of(map);

        var finish = Assert.Single(structure.Finishes);
        Assert.Equal(new Vector3(688, 267, 352), finish);
    }

    [Fact]
    public void SpawnToFinish_IsMeasuredToTheNearestFinish()
    {
        var map = TestMaps.Map(blocks:
        [
            FreeWaypoint("Spawn", 0, 100, 0),
            FreeWaypoint("Goal", 40, 40, 120),
            FreeWaypoint("Goal", 3000, 0, 0),
        ]);

        var structure = MapStructure.Of(map);

        Assert.Equal(2, structure.Finishes.Count);
        Assert.Equal(new Vector3(0, 100, 0), structure.Spawn);
        Assert.Equal(140f, structure.SpawnToFinish!.Value, 0.01f);
        Assert.Equal(60f, structure.HeightDrop!.Value, 0.01f);
    }

    [Fact]
    public void ASpawnPlacedAsAnItem_IsTheSpawn()
    {
        var map = TestMaps.Map(
            blocks: [FreeWaypoint("Goal", 0, 8, 64)],
            items: [new MapItem("SpawnItem", "Nadeo", new Vector3(0, 8, 0), default, Waypoint: "Spawn")]);

        Assert.Equal(new Vector3(0, 8, 0), MapStructure.Of(map).Spawn);
    }

    [Fact]
    public void WithoutASpawn_NothingIsMeasured()
    {
        var structure = MapStructure.Of(TestMaps.Map(blocks: [FreeWaypoint("Goal", 0, 8, 64)]));

        Assert.Null(structure.Spawn);
        Assert.Null(structure.SpawnToFinish);
        Assert.Null(structure.HeightDrop);
    }

    [Fact]
    public void CheckpointPieces_AreGroupedLikeFinishes_AndLinkedCheckpointsCount()
    {
        var map = TestMaps.Map(blocks:
        [
            FreeWaypoint("Checkpoint", 0, 8, 0),
            FreeWaypoint("Checkpoint", 8, 8, 0),
            FreeWaypoint("LinkedCheckpoint", 1000, 8, 0),
        ]);

        Assert.Equal(2, MapStructure.Of(map).Checkpoints.Count);
    }

    [Fact]
    public void Extent_SpansEveryBlockAndItem()
    {
        var map = TestMaps.Map(
            blocks: [new MapBlock("PlatformTechBase", 0, 9, 0, "North"), new MapBlock("PlatformTechBase", 10, 20, 5, "North")],
            items: [new MapItem("Summer", "Nadeo", new Vector3(-16, 400, 64), default)]);

        var extent = MapStructure.Of(map).Extent;

        Assert.Equal(new Vector3(-16, 8, 0), extent.Min);
        Assert.Equal(new Vector3(320, 400, 160), extent.Max);
    }
}
