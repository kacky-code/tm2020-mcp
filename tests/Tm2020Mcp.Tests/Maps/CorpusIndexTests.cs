using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class CorpusIndexTests
{
    [Fact]
    public void TheEdition_IsTheFirstFolderUnderTheCorpusRoot()
    {
        var root = Path.Combine("corpus", "Maps");

        Assert.Equal("KR3", CorpusIndex.EditionOf(root, Path.Combine(root, "KR3", "Kacky Reloaded #201.Map.Gbx")));
        Assert.Equal("KR3", CorpusIndex.EditionOf(root, Path.Combine(root, "KR3", "fixed", "a.Map.Gbx")));
        Assert.Equal("", CorpusIndex.EditionOf(root, Path.Combine(root, "loose.Map.Gbx")));
    }

    [Fact]
    public void Editions_AreSortedByTheirNumber_NotAlphabetically()
    {
        var index = CorpusIndex.Build(
        [
            new CorpusMap("KR10", TestMaps.Map()),
            new CorpusMap("KR2", TestMaps.Map()),
        ]);

        Assert.Equal(["KR2", "KR10"], index.Editions.Select(e => e.Edition));
    }

    [Fact]
    public void AnEditionSummary_CountsBlocksItemsAndWaypoints()
    {
        var spawnOnItem = TestMaps.Map(
            blocks:
            [
                new MapBlock("PlatformTechBase", 1, 9, 1, "North"),
                new MapBlock("PlatformTechBase", 2, 9, 1, "North"),
                new MapBlock("GateExpandableFinish", -1, 0, -1, "", IsFree: true, Position: new Vector3(0, 8, 300), Waypoint: "Goal"),
            ],
            items:
            [
                new MapItem("SpawnItem", "Nadeo", new Vector3(0, 8, 0), default, Waypoint: "Spawn"),
                new MapItem("Kacky\\Ramp.Item.Gbx", "mapper", new Vector3(0, 8, 0), default),
            ],
            authorTimeMs: 9000);
        var spawnOnBlock = TestMaps.Map(
            blocks:
            [
                new MapBlock("PlatformTechBase", 1, 9, 1, "North"),
                new MapBlock("RoadTechStart", 1, 9, 2, "North", Waypoint: "Spawn"),
                new MapBlock("RoadTechFinish", 1, 9, 12, "North", Waypoint: "Goal"),
                new MapBlock("GateCheckpoint", 1, 9, 6, "North", Waypoint: "Checkpoint"),
            ],
            authorTimeMs: 7000);

        var index = CorpusIndex.Build([new CorpusMap("KR1", spawnOnItem), new CorpusMap("KR1", spawnOnBlock)]);

        var kr1 = Assert.Single(index.Editions);
        Assert.Equal(2, kr1.Maps);
        Assert.Equal(1, kr1.SpawnOnItem);
        Assert.Equal(1, kr1.MapsWithCheckpoints);
        Assert.Equal(8000, kr1.MedianAuthorTimeMs);
        Assert.Equal(1, kr1.CustomItems);

        var platform = kr1.TopBlocks.First();
        Assert.Equal("PlatformTechBase", platform.Name);
        Assert.Equal(3, platform.Count);
        Assert.Equal(2, platform.MapsUsing);

        Assert.Equal(2, index.Maps.Count);
        Assert.All(index.Maps, m => Assert.Equal("KR1", m.Edition));
    }

    [Fact]
    public void TheSummary_NamesEachEdition_AndTheMapsThatFailedToParse()
    {
        var index = CorpusIndex.Build(
        [
            new CorpusMap("KR1", TestMaps.Map(blocks: [new MapBlock("PlatformTechBase", 1, 9, 1, "North")])),
            new CorpusMap("KR2", TestMaps.Map()),
        ]);

        var summary = index.FormatSummary(failures: ["KR2/broken.Map.Gbx: unexpected end of stream"]);

        Assert.Contains("KR1: 1 map(s)", summary);
        Assert.Contains("KR2: 1 map(s)", summary);
        Assert.Contains("PlatformTechBase", summary);
        Assert.Contains("KR2/broken.Map.Gbx: unexpected end of stream", summary);
    }

    [Fact]
    public void BlocksFoundInBaseMaps_AreCountedAsCanvas_AndKeptOutOfTheVocabulary()
    {
        var canvas = CorpusIndex.CanvasFrom(
        [
            TestMaps.Map(blocks: [new MapBlock("DecoWallWaterBase", 1, 8, 1, "North")]),
            TestMaps.Map(blocks: [new MapBlock("Stadium\\GrassRemover.Block.Gbx_CustomBlock", 1, 8, 1, "North")]),
        ]);
        var map = TestMaps.Map(blocks:
        [
            new MapBlock("DecoWallWaterBase", 1, 8, 1, "North"),
            new MapBlock("DecoWallWaterBase", 2, 8, 1, "North"),
            new MapBlock("PlatformTechBase", 1, 9, 1, "North"),
        ]);

        var index = CorpusIndex.Build([new CorpusMap("KR1", map)], canvas);

        var summary = Assert.Single(index.Maps);
        Assert.Equal(2, summary.CanvasBlocks);
        Assert.Equal(1, summary.GridBlocks);
        Assert.Equal(["PlatformTechBase"], index.Editions[0].TopBlocks.Select(u => u.Name));
    }
}
