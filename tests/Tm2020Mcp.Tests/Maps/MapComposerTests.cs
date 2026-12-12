using System.IO.Compression;
using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

public sealed class MapComposerTests
{
    private static byte[] Zip(params string[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var name in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(name);
            }
        return buffer.ToArray();
    }

    private static string[] Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));
        return archive.Entries.Select(e => e.FullName).Order().ToArray();
    }

    [Fact]
    public void BlockUnitCoord_IsTheGridCellOfAWorldPosition_WithGridYEightAtWorldZero()
    {
        Assert.Equal((3, 13, 2), MapComposer.BlockUnitCoord(new Vector3(100, 40, 70)));
        Assert.Equal((-1, 7, 0), MapComposer.BlockUnitCoord(new Vector3(-0.5f, -1, 31.9f)));
    }

    [Fact]
    public void EmbeddedItems_KeepsOnlyTheModelsUsed_PlusWhatTheBaseMapAlreadyEmbeds()
    {
        var donor = Zip("Items/Movers/Slider.Item.Gbx", "Items/Movers/Spinner.Item.Gbx", "Items/Deco/Tree.Item.Gbx");
        var baseZip = Zip("Items/Base/Sign.Item.Gbx");

        var zip = MapComposer.EmbeddedItems(donor, baseZip, ["Movers\\Slider.Item.Gbx"]);

        Assert.Equal(["Items/Base/Sign.Item.Gbx", "Items/Movers/Slider.Item.Gbx"], Entries(zip));
    }

    [Fact]
    public void EmbeddedItems_NamesEveryModelTheDonorDoesNotEmbed()
    {
        var donor = Zip("Items/Movers/Slider.Item.Gbx");

        var ex = Assert.Throws<ArgumentException>(() =>
            MapComposer.EmbeddedItems(donor, null, ["Movers\\Slider.Item.Gbx", "Movers\\Missing.Item.Gbx", "Other\\Gone.Item.Gbx"]));

        Assert.Contains("Movers\\Missing.Item.Gbx", ex.Message);
        Assert.Contains("Other\\Gone.Item.Gbx", ex.Message);
    }

    [Fact]
    public void NewMapUid_IsTwentySevenUrlSafeCharacters_AndDiffersEachTime()
    {
        var a = MapComposer.NewMapUid();
        var b = MapComposer.NewMapUid();

        Assert.Equal(27, a.Length);
        Assert.Matches("^[A-Za-z0-9_]{27}$", a);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void MoveGroup_PutsTheGroupsMinimumCornerOnTheTarget_AndKeepsItsShape()
    {
        Vector3[] finish = [new(500, 20, 600), new(532, 28, 600), new(500, 20, 632)];

        var moved = MapComposer.MoveGroup(finish, new Vector3(100, 8, 100));

        Assert.Equal([new(100, 8, 100), new(132, 16, 100), new(100, 8, 132)], moved);
    }

    [Fact]
    public void Compose_RefusesToOverwriteTheBaseOrTheDonorMap()
    {
        var path = Path.Combine(Path.GetTempPath(), "base.Map.Gbx");
        var composition = new MapComposition(path, "donor.Map.Gbx", path, "Test", null, null, []);

        var ex = Assert.Throws<ArgumentException>(() => new MapComposer().Compose(composition));

        Assert.Contains("Refusing to overwrite", ex.Message);
    }
}
