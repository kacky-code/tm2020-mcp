using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class MovingItemTests
{
    /// <summary>KR7 #497's mover: slide X -256..0 over 15 s and back, spin Y 0..360 every 6.6 s.</summary>
    private static readonly ItemMotion Slider = new(
        "X", -256, 0, [new MotionStep("QuadInOut", false, 15000), new MotionStep("QuadInOut", true, 15000)],
        "Y", 0, 360, [new MotionStep("Linear", false, 6600)]);

    private static readonly ItemMotion Still = new("X", 0, 0, [new MotionStep("Linear", false, 1000)], "Y", 0, 0, []);

    private static MapItem Placed(string name, ItemMotion? motion, string phase = "None") =>
        new(name, "mapper", new Vector3(0, 8, 0), default) { Motion = motion, Phase = phase };

    [Fact]
    public void AMotion_MovesOnlyWhenARangeIsNotEmpty_AndItsPeriodIsTheSumOfItsSteps()
    {
        Assert.True(Slider.Moves);
        Assert.True(Slider.Translates);
        Assert.True(Slider.Rotates);
        Assert.Equal(30000, Slider.TranslationPeriodMs);
        Assert.Equal(6600, Slider.RotationPeriodMs);
        Assert.False(Still.Moves);
    }

    [Fact]
    public void AMapSummary_ListsEachMoverModel_WithItsMotionPlacedCountAndPhases()
    {
        var map = TestMaps.Map(items:
        [
            Placed("Movers/Slider.Item.Gbx", Slider),
            Placed("Movers/Slider.Item.Gbx", Slider, phase: "Half"),
            Placed("Movers/Slider.Item.Gbx", Slider),
            Placed("Movers/Frozen.Item.Gbx", Still),
            Placed("Kacky/Ramp.Item.Gbx", null),
        ]);

        var summary = MapSummary.Of(new CorpusMap("KR7", map), new HashSet<string>());

        Assert.Equal(3, summary.Movers);
        Assert.Equal(1, summary.StillKinematic);
        var slider = Assert.Single(summary.MoverModels);
        Assert.Equal("Movers/Slider.Item.Gbx", slider.Name);
        Assert.Equal(3, slider.Placed);
        Assert.Equal(Slider, slider.Motion);
        Assert.Equal(2, slider.Phases["None"]);
        Assert.Equal(1, slider.Phases["Half"]);
    }

    [Fact]
    public void AnEditionSummary_CountsMapsWithMovers_AndPlacedMovers()
    {
        var index = CorpusIndex.Build(
        [
            new CorpusMap("KR7", TestMaps.Map(items: [Placed("A.Item.Gbx", Slider), Placed("A.Item.Gbx", Slider)])),
            new CorpusMap("KR7", TestMaps.Map(items: [Placed("B.Item.Gbx", Still)])),
            new CorpusMap("KR7", TestMaps.Map()),
        ]);

        var kr7 = Assert.Single(index.Editions);
        Assert.Equal(1, kr7.MapsWithMovers);
        Assert.Equal(2, kr7.Movers);
        Assert.Contains("movers: 2 placed in 1 map(s)", index.FormatSummary());
    }
}
