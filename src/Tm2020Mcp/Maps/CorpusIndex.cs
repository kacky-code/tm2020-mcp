using System.Text;
using System.Text.RegularExpressions;

namespace Tm2020Mcp.Maps;

/// <summary>One map in a corpus, labelled with the edition it came from.</summary>
public sealed record CorpusMap(string Edition, MapGbxFile Map);

/// <summary>
/// What a corpus of maps is made of, per edition and per map. Built from parsed maps only, so
/// it needs no running game.
/// </summary>
public sealed record CorpusIndex(IReadOnlyList<EditionSummary> Editions, IReadOnlyList<MapSummary> Maps)
{
    public const int TopCount = 25;

    /// <summary>The first folder under the corpus root, or "" for a map that sits in the root.</summary>
    public static string EditionOf(string root, string mapPath)
    {
        var relative = Path.GetRelativePath(root, mapPath);
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Length > 1 ? parts[0] : "";
    }

    /// <summary>
    /// The block names a base map is built from, such as terrain removers and water fill.
    /// Waypoints are left out: a base map may carry a placeholder start and finish.
    /// </summary>
    public static IReadOnlySet<string> CanvasFrom(IEnumerable<MapGbxFile> baseMaps) =>
        baseMaps
            .SelectMany(m => m.Blocks)
            .Where(b => !b.IsStart && !b.IsFinish)
            .Select(b => b.Name)
            .ToHashSet(StringComparer.Ordinal);

    public static CorpusIndex Build(IEnumerable<CorpusMap> corpus, IReadOnlySet<string>? canvas = null)
    {
        canvas ??= new HashSet<string>();
        var maps = corpus.Select(m => MapSummary.Of(m, canvas)).ToArray();
        var editions = maps
            .GroupBy(m => m.Edition)
            .OrderBy(g => NaturalKey(g.Key), StringComparer.Ordinal)
            .Select(g => EditionSummary.Of(g.Key, g.ToArray()))
            .ToArray();

        return new CorpusIndex(editions, maps);
    }

    /// <summary>A short per-edition report; the full detail is in the JSON index.</summary>
    public string FormatSummary(IReadOnlyList<string>? failures = null, int topShown = 8)
    {
        var report = new StringBuilder();
        report.AppendLine($"{Maps.Count} map(s) in {Editions.Count} edition(s).");

        foreach (var e in Editions)
        {
            report.AppendLine();
            report.AppendLine($"{(e.Edition.Length == 0 ? "(root)" : e.Edition)}: {e.Maps} map(s)");
            report.AppendLine($"  median grid blocks {Show(e.MedianGridBlocks)}, canvas blocks {Show(e.MedianCanvasBlocks)}, free blocks {Show(e.MedianFreeBlocks)}, items {Show(e.MedianItems)}; custom items {e.CustomItems}");
            report.AppendLine($"  spawn on an item in {e.SpawnOnItem}, checkpoints in {e.MapsWithCheckpoints}");
            report.AppendLine($"  movers: {e.Movers} placed in {e.MapsWithMovers} map(s)");
            report.AppendLine($"  median spawn to finish {Show(e.MedianSpawnToFinish)} units, height drop {Show(e.MedianHeightDrop)}, map height {Show(e.MedianHeight)}, author time {Show(e.MedianAuthorTimeMs / 1000f)} s");
            report.AppendLine($"  blocks: {string.Join(", ", e.TopBlocks.Take(topShown).Select(u => $"{u.Name} {u.Count} ({u.MapsUsing} maps)"))}");
            report.AppendLine($"  items: {string.Join(", ", e.TopItems.Take(topShown).Select(u => $"{u.Name} {u.Count} ({u.MapsUsing} maps)"))}");
        }

        if (failures is { Count: > 0 })
        {
            report.AppendLine();
            report.AppendLine($"{failures.Count} map(s) failed to parse:");
            foreach (var failure in failures)
                report.AppendLine($"  {failure}");
        }

        return report.ToString().TrimEnd();
    }

    private static string Show(float? value) => value is { } v ? v.ToString("0.#") : "-";

    private static string NaturalKey(string value) =>
        Regex.Replace(value, @"\d+", m => m.Value.PadLeft(10, '0'));

    internal static float? Median(IEnumerable<float> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
            return null;

        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2f;
    }
}

/// <summary>One map's facts, kept so a summary can be traced back to the maps behind it.</summary>
public sealed record MapSummary(
    string Edition,
    string FileName,
    string MapName,
    string? Uid,
    string? AuthorLogin,
    int? AuthorTimeMs,
    string? Decoration,
    int GridBlocks,
    int CanvasBlocks,
    int FreeBlocks,
    int Items,
    int CustomItems,
    bool SpawnOnItem,
    MapStructure Structure,
    IReadOnlyDictionary<string, int> BlockCounts,
    IReadOnlyDictionary<string, int> ItemCounts,
    int Movers,
    int StillKinematic,
    IReadOnlyList<MoverModel> MoverModels)
{
    public static MapSummary Of(CorpusMap entry, IReadOnlySet<string> canvas)
    {
        var map = entry.Map;
        var route = map.Blocks.Where(b => !canvas.Contains(b.Name)).ToArray();
        var movers = map.Items.Where(i => i.Motion is { Moves: true }).ToArray();
        return new MapSummary(
            entry.Edition,
            map.FileName,
            map.MapName,
            map.Uid,
            map.AuthorLogin,
            map.AuthorTimeMs,
            map.Decoration,
            route.Count(b => !b.IsFree),
            map.Blocks.Count - route.Length,
            route.Count(b => b.IsFree),
            map.Items.Count,
            map.Items.Count(i => i.IsCustom),
            map.Items.Any(i => i.Waypoint is { } tag && MapWaypoint.IsSpawnTag(tag)),
            MapStructure.Of(map),
            route.GroupBy(b => b.Name).ToDictionary(g => g.Key, g => g.Count()),
            map.Items.Where(i => !i.IsCustom).GroupBy(i => i.Name).ToDictionary(g => g.Key, g => g.Count()),
            movers.Length,
            map.Items.Count(i => i.Motion is { Moves: false }),
            movers
                .GroupBy(i => i.Name)
                .Select(g => new MoverModel(
                    g.Key,
                    g.Count(),
                    g.First().Motion!,
                    g.GroupBy(i => i.Phase).ToDictionary(p => p.Key, p => p.Count())))
                .OrderByDescending(m => m.Placed)
                .ToArray());
    }
}

/// <summary>One moving item model on a map: how often it is placed, how it moves, and its start phases.</summary>
public sealed record MoverModel(string Name, int Placed, ItemMotion Motion, IReadOnlyDictionary<string, int> Phases);

/// <summary>How often a block or item is used: in total, and by how many maps.</summary>
public sealed record UsageCount(string Name, int Count, int MapsUsing);

public sealed record EditionSummary(
    string Edition,
    int Maps,
    float? MedianGridBlocks,
    float? MedianCanvasBlocks,
    float? MedianFreeBlocks,
    float? MedianItems,
    int CustomItems,
    int SpawnOnItem,
    int MapsWithCheckpoints,
    float? MedianSpawnToFinish,
    float? MedianHeightDrop,
    float? MedianHeight,
    float? MedianAuthorTimeMs,
    IReadOnlyList<UsageCount> TopBlocks,
    IReadOnlyList<UsageCount> TopItems,
    int MapsWithMovers,
    int Movers)
{
    public static EditionSummary Of(string edition, IReadOnlyList<MapSummary> maps) => new(
        edition,
        maps.Count,
        CorpusIndex.Median(maps.Select(m => (float)m.GridBlocks)),
        CorpusIndex.Median(maps.Select(m => (float)m.CanvasBlocks)),
        CorpusIndex.Median(maps.Select(m => (float)m.FreeBlocks)),
        CorpusIndex.Median(maps.Select(m => (float)m.Items)),
        maps.Sum(m => m.CustomItems),
        maps.Count(m => m.SpawnOnItem),
        maps.Count(m => m.Structure.Checkpoints.Count > 0),
        CorpusIndex.Median(maps.Where(m => m.Structure.SpawnToFinish is not null).Select(m => m.Structure.SpawnToFinish!.Value)),
        CorpusIndex.Median(maps.Where(m => m.Structure.HeightDrop is not null).Select(m => m.Structure.HeightDrop!.Value)),
        CorpusIndex.Median(maps.Select(m => m.Structure.Extent.Height)),
        CorpusIndex.Median(maps.Where(m => m.AuthorTimeMs is not null).Select(m => (float)m.AuthorTimeMs!.Value)),
        Top(maps.Select(m => m.BlockCounts)),
        Top(maps.Select(m => m.ItemCounts)),
        maps.Count(m => m.Movers > 0),
        maps.Sum(m => m.Movers));

    private static IReadOnlyList<UsageCount> Top(IEnumerable<IReadOnlyDictionary<string, int>> perMap) =>
        perMap
            .SelectMany(counts => counts)
            .GroupBy(kv => kv.Key)
            .Select(g => new UsageCount(g.Key, g.Sum(kv => kv.Value), g.Count()))
            .OrderByDescending(u => u.Count)
            .ThenBy(u => u.Name, StringComparer.Ordinal)
            .Take(CorpusIndex.TopCount)
            .ToArray();
}
