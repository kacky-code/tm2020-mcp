using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class NearestObjectTests
{
    [Fact]
    public void NearestTo_MeasuresAGridBlockFromTheCentreOfItsCell()
    {
        var map = TestMaps.Map(blocks: [new MapBlock("PlatformTechBase", 2, 9, 3, "North")]);

        var nearest = map.NearestTo(new Vector3(2 * 32 + 16, 10, 3 * 32 + 16))!;

        Assert.Equal("PlatformTechBase", nearest.Name);
        Assert.Equal(2f, nearest.DistanceM, 0.01f);
    }

    [Fact]
    public void NearestTo_PrefersAnItem_ThatSitsCloserThanAnyBlock()
    {
        var map = TestMaps.Map(
            blocks: [new MapBlock("PlatformTechBase", 0, 9, 0, "North")],
            items: [new MapItem("Kacky/Platform.Item.Gbx", "mapper", new Vector3(200, 8, 200), default)]);

        var nearest = map.NearestTo(new Vector3(201, 9, 200))!;

        Assert.Equal("Kacky/Platform.Item.Gbx", nearest.Name);
        Assert.True(nearest.IsItem);
    }

    [Fact]
    public void NearestTo_MeasuresAFreeBlockFromItsOwnPosition()
    {
        var map = TestMaps.Map(blocks: [new MapBlock("PlatformTechBase", -1, 0, -1, "", IsFree: true, Position: new Vector3(500, 40, 500))]);

        Assert.Equal(0f, map.NearestTo(new Vector3(500, 40, 500))!.DistanceM, 0.01f);
    }

    [Fact]
    public void NearestTo_IsNull_OnAnEmptyMap()
    {
        Assert.Null(TestMaps.Map().NearestTo(new Vector3(0, 0, 0)));
    }
}
