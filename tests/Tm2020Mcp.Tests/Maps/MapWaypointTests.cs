using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class MapWaypointTests
{
    [Fact]
    public void WorldPosition_OfAGridBlock_SitsEightLevelsBelowItsGridY()
    {
        var block = new MapBlock("PlatformTechBase", 24, 9, 10, "North");

        Assert.Equal(new Vector3(768, 8, 320), block.WorldPosition);
    }

    [Fact]
    public void WorldPosition_OfAFreeBlock_IsItsOwnPosition()
    {
        var block = new MapBlock("RoadTechStart", -1, 0, -1, "", IsFree: true,
            Position: new Vector3(800, 300, 400));

        Assert.Equal(new Vector3(800, 300, 400), block.WorldPosition);
    }

    [Fact]
    public void TheWaypointTag_DecidesStartAndFinish_OverTheBlockName()
    {
        var gateStart = new MapBlock("GateSpecialSomething", 1, 9, 1, "North", Waypoint: "Spawn");
        var gateFinish = new MapBlock("GateExpandableFinish", 1, 9, 1, "North", Waypoint: "Goal");
        var multilap = new MapBlock("RoadTechStartFinish", 1, 9, 1, "North", Waypoint: "StartFinish");
        var decoFinish = new MapBlock("DecoFinish", 1, 9, 1, "North", Waypoint: "None");

        Assert.True(gateStart.IsStart);
        Assert.True(gateFinish.IsFinish);
        Assert.False(gateFinish.IsStart);
        Assert.True(multilap.IsStart);
        Assert.True(multilap.IsFinish);
        Assert.False(decoFinish.IsFinish);
    }

    [Fact]
    public void WithoutAWaypointTag_TheBlockNameStillDecides()
    {
        Assert.True(new MapBlock("RoadTechStart", 1, 9, 1, "North").IsStart);
        Assert.True(new MapBlock("RoadTechFinish", 1, 9, 1, "North").IsFinish);
    }

    [Fact]
    public void Waypoints_CollectBlocksAndItems_AndAnItemSpawnCounts()
    {
        var map = TestMaps.Map(
            blocks:
            [
                new MapBlock("PlatformTechBase", 24, 9, 24, "North"),
                new MapBlock("GateExpandableFinish", -1, 0, -1, "", IsFree: true,
                    Position: new Vector3(692, 267, 352), Waypoint: "Goal"),
            ],
            items:
            [
                new MapItem("Summer", "Nadeo", new Vector3(10, 20, 30), default),
                new MapItem("SpawnItem", "Nadeo", new Vector3(800, 300, 400), default, Waypoint: "Spawn"),
            ]);

        Assert.Collection(
            map.Waypoints.OrderBy(w => w.Tag),
            goal =>
            {
                Assert.Equal("Goal", goal.Tag);
                Assert.False(goal.IsItem);
            },
            spawn =>
            {
                Assert.Equal("Spawn", spawn.Tag);
                Assert.True(spawn.IsItem);
                Assert.Equal(new Vector3(800, 300, 400), spawn.Position);
            });
    }

    [Fact]
    public void AnItemIsCustom_WhenItsModelIsAnItemFile()
    {
        Assert.True(new MapItem("Kacky\\Ramp.Item.Gbx", "someLogin", default, default).IsCustom);
        Assert.False(new MapItem("Summer", "Nadeo", default, default).IsCustom);
    }
}
