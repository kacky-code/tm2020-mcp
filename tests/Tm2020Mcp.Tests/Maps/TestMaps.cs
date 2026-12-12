using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Tests.Maps;

internal static class TestMaps
{
    public static MapGbxFile Map(
        IReadOnlyList<MapBlock>? blocks = null,
        IReadOnlyList<MapItem>? items = null,
        string name = "Kacky Reloaded #1",
        int? authorTimeMs = null) =>
        new("map.Map.Gbx", name, "48x48Day", "<48, 40, 48>", blocks ?? [])
        {
            Items = items ?? [],
            AuthorTimeMs = authorTimeMs,
        };
}
