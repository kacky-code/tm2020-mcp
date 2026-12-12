namespace Tm2020Mcp.Maps;

/// <summary>
/// One block read out of a .Map.Gbx, flattened away from the GBX.NET types so the analysis
/// below can be exercised without map files.
/// </summary>
/// <param name="Direction">North, East, South or West. Free blocks carry a rotation instead
/// and report an empty direction.</param>
/// <param name="Position">
/// World position, for free blocks only. A free block's grid <c>Coord</c> is meaningless -
/// the engine reports it as &lt;-1, 0, -1&gt; - so anything geometric about modern maps has to
/// come from here. One grid cell is 32 world units across and 8 tall.
/// </param>
/// <param name="Rotation">Yaw, pitch and roll in radians, for free blocks only.</param>
/// <param name="Waypoint">The waypoint tag (Spawn, Checkpoint, LinkedCheckpoint, Goal,
/// StartFinish), or null when the block carries none.</param>
public sealed record MapBlock(
    string Name,
    int X,
    int Y,
    int Z,
    string Direction,
    bool IsFree = false,
    int Variant = 0,
    Vector3? Position = null,
    Vector3? Rotation = null,
    string? Waypoint = null)
{
    public const float CellWidth = 32f;
    public const float CellHeight = 8f;

    /// <summary>
    /// Grid y of world y = 0. Measured over 74,675 items snapped onto grid blocks in KR1-KR7.
    /// </summary>
    public const int GridYAtWorldZero = 8;

    /// <summary>The cell a free block sits in, derived from its world position.</summary>
    public (int X, int Y, int Z)? GridCell => Position is { } p
        ? ((int)MathF.Floor(p.X / CellWidth),
           (int)MathF.Floor(p.Y / CellHeight) + GridYAtWorldZero,
           (int)MathF.Floor(p.Z / CellWidth))
        : null;

    /// <summary>
    /// Where the block sits in world units: its own position for a free block, the minimum
    /// corner of its cell for a grid block.
    /// </summary>
    public Vector3 WorldPosition => Position
        ?? new Vector3(X * CellWidth, (Y - GridYAtWorldZero) * CellHeight, Z * CellWidth);

    /// <summary>True when the block is tilted out of the flat grid orientation.</summary>
    public bool IsTilted => Rotation is { } r
        && (MathF.Abs(r.Y) > 0.01f || MathF.Abs(r.Z) > 0.01f);

    public bool IsRoad => Name.StartsWith("Road", StringComparison.OrdinalIgnoreCase);

    public bool IsStart => Waypoint is null
        ? Name.EndsWith("Start", StringComparison.Ordinal)
        : MapWaypoint.IsSpawnTag(Waypoint);

    public bool IsFinish => Waypoint is null
        ? Name.EndsWith("Finish", StringComparison.Ordinal)
        : MapWaypoint.IsGoalTag(Waypoint);
}

/// <summary>One placed item. Its position and rotation are always absolute.</summary>
/// <param name="Author">The model's author: "Nadeo" for stock items, a login for custom ones.</param>
/// <param name="Rotation">Yaw, pitch and roll in radians.</param>
public sealed record MapItem(
    string Name,
    string? Author,
    Vector3 Position,
    Vector3 Rotation,
    string? Waypoint = null)
{
    /// <summary>True for an embedded custom item, whose model id is a path to an item file.</summary>
    public bool IsCustom => Name.EndsWith(".Gbx", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A spawn, checkpoint or finish piece, from a block or an item.</summary>
public sealed record MapWaypoint(string Tag, string Name, Vector3 Position, bool IsItem)
{
    public static bool IsSpawnTag(string tag) => tag is "Spawn" or "StartFinish";

    public static bool IsGoalTag(string tag) => tag is "Goal" or "StartFinish";

    public static bool IsCheckpointTag(string tag) => tag is "Checkpoint" or "LinkedCheckpoint";
}

/// <summary>Three floats. Meaning depends on use: world units for a position, radians for a rotation.</summary>
public readonly record struct Vector3(float X, float Y, float Z)
{
    public override string ToString() => $"<{X:0.##}, {Y:0.##}, {Z:0.##}>";
}

/// <summary>A parsed map: header facts, its blocks and its items.</summary>
public sealed record MapGbxFile(
    string FileName,
    string MapName,
    string? Decoration,
    string? Size,
    IReadOnlyList<MapBlock> Blocks)
{
    public IReadOnlyList<MapItem> Items { get; init; } = [];

    public string? Uid { get; init; }

    public string? AuthorLogin { get; init; }

    public int? AuthorTimeMs { get; init; }

    public IEnumerable<MapWaypoint> Waypoints =>
        Blocks.Where(b => b.Waypoint is not null)
            .Select(b => new MapWaypoint(b.Waypoint!, b.Name, b.WorldPosition, IsItem: false))
            .Concat(Items.Where(i => i.Waypoint is not null)
                .Select(i => new MapWaypoint(i.Waypoint!, i.Name, i.Position, IsItem: true)));

    public int FreeBlockCount => Blocks.Count(b => b.IsFree);

    public int TiltedBlockCount => Blocks.Count(b => b.IsTilted);
}
