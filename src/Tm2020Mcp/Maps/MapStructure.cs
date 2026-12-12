namespace Tm2020Mcp.Maps;

/// <summary>
/// How a map is laid out: where it spawns, where it finishes, and how much space it spans.
/// A Kacky finish or checkpoint gate is usually several pieces side by side, so pieces that
/// sit close together count as one.
/// </summary>
public sealed record MapStructure(
    Vector3? Spawn,
    IReadOnlyList<Vector3> Finishes,
    IReadOnlyList<Vector3> Checkpoints,
    float? SpawnToFinish,
    float? HeightDrop,
    MapExtent Extent)
{
    public const float DefaultGateRadius = 64f;

    public static MapStructure Of(MapGbxFile map, float gateRadius = DefaultGateRadius)
    {
        var waypoints = map.Waypoints.ToArray();
        Vector3? spawn = waypoints.FirstOrDefault(w => MapWaypoint.IsSpawnTag(w.Tag))?.Position;
        var finishes = Cluster(waypoints.Where(w => MapWaypoint.IsGoalTag(w.Tag)).Select(w => w.Position), gateRadius);
        var checkpoints = Cluster(waypoints.Where(w => MapWaypoint.IsCheckpointTag(w.Tag)).Select(w => w.Position), gateRadius);

        float? distance = null;
        float? drop = null;
        if (spawn is { } s && finishes.Count > 0)
        {
            var nearest = finishes.MinBy(f => Distance(s, f));
            distance = Distance(s, nearest);
            drop = s.Y - nearest.Y;
        }

        return new MapStructure(spawn, finishes, checkpoints, distance, drop, MapExtent.Of(map));
    }

    public static float Distance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static IReadOnlyList<Vector3> Cluster(IEnumerable<Vector3> points, float radius)
    {
        var clusters = new List<List<Vector3>>();
        foreach (var point in points)
        {
            var near = clusters.Where(c => c.Any(p => Distance(p, point) <= radius)).ToList();
            var merged = new List<Vector3> { point };
            foreach (var cluster in near)
            {
                merged.AddRange(cluster);
                clusters.Remove(cluster);
            }

            clusters.Add(merged);
        }

        return clusters
            .Select(c => new Vector3(c.Average(p => p.X), c.Average(p => p.Y), c.Average(p => p.Z)))
            .ToArray();
    }
}

/// <summary>The world-space box around every block and item origin in a map.</summary>
public readonly record struct MapExtent(Vector3 Min, Vector3 Max)
{
    public static MapExtent Of(MapGbxFile map)
    {
        var points = map.Blocks.Select(b => b.WorldPosition).Concat(map.Items.Select(i => i.Position)).ToArray();
        if (points.Length == 0)
            return default;

        return new MapExtent(
            new Vector3(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z)),
            new Vector3(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z)));
    }

    public float Height => Max.Y - Min.Y;
}
