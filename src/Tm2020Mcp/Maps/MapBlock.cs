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

    /// <summary>The motion of a kinematic (moving) item model, or null for an item that never moves.</summary>
    public ItemMotion? Motion { get; init; }

    /// <summary>The placed item's <c>AnimPhaseOffset</c>, which shifts where its motion starts.</summary>
    public string Phase { get; init; } = "None";
}

/// <summary>One step of a motion: its easing, whether it runs backwards, and how long it takes.</summary>
public sealed record MotionStep(string Ease, bool Reverse, int DurationMs);

/// <summary>
/// How a moving item moves, flattened from its <c>NPlugDyna_SKinematicConstraint</c>: a slide along
/// <paramref name="TransAxis"/> between two offsets and a spin around <paramref name="RotAxis"/> between
/// two angles, each driven by its own steps. A model with both ranges empty is kinematic but still.
/// </summary>
public sealed record ItemMotion(
    string TransAxis,
    float TransMin,
    float TransMax,
    IReadOnlyList<MotionStep> Translation,
    string RotAxis,
    float AngleMinDeg,
    float AngleMaxDeg,
    IReadOnlyList<MotionStep> Rotation)
{
    public bool Translates => TransMax != TransMin && Translation.Count > 0;

    public bool Rotates => AngleMaxDeg != AngleMinDeg && Rotation.Count > 0;

    public bool Moves => Translates || Rotates;

    public int TranslationPeriodMs => Translation.Sum(s => s.DurationMs);

    public int RotationPeriodMs => Rotation.Sum(s => s.DurationMs);

    /// <summary>Records compare lists by reference; two motions are equal when every field and step is.</summary>
    public bool Equals(ItemMotion? other) =>
        other is not null
        && TransAxis == other.TransAxis && TransMin == other.TransMin && TransMax == other.TransMax
        && RotAxis == other.RotAxis && AngleMinDeg == other.AngleMinDeg && AngleMaxDeg == other.AngleMaxDeg
        && Translation.SequenceEqual(other.Translation) && Rotation.SequenceEqual(other.Rotation);

    public override int GetHashCode() => HashCode.Combine(TransAxis, TransMin, TransMax, RotAxis, AngleMinDeg, AngleMaxDeg);

    public override string ToString() =>
        string.Join("; ", new[]
        {
            Translates ? $"slide {TransAxis} {TransMin:0.#}..{TransMax:0.#} every {TranslationPeriodMs / 1000f:0.#} s ({string.Join("/", Translation.Select(s => s.Ease).Distinct())})" : null,
            Rotates ? $"spin {RotAxis} {AngleMinDeg:0.#}..{AngleMaxDeg:0.#} deg every {RotationPeriodMs / 1000f:0.#} s" : null,
        }.Where(s => s is not null).DefaultIfEmpty("still"));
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

    /// <summary>
    /// The block or item nearest to a world point, or null on an empty map. A grid block counts from
    /// the centre of its cell at its base; a free block and an item from their own position. This
    /// names what a car most likely touched, not the exact surface: blocks larger than a cell are
    /// measured from their first cell.
    /// </summary>
    public MapObject? NearestTo(Vector3 point)
    {
        var blocks = Blocks.Select(b => new MapObject(
            b.Name,
            IsItem: false,
            b.IsFree ? b.WorldPosition : b.WorldPosition with
            {
                X = b.WorldPosition.X + MapBlock.CellWidth / 2,
                Z = b.WorldPosition.Z + MapBlock.CellWidth / 2,
            },
            0f));
        var items = Items.Select(i => new MapObject(i.Name, IsItem: true, i.Position, 0f));

        return blocks.Concat(items)
            .Select(o => o with { DistanceM = Distance(o.Position, point) })
            .MinBy(o => o.DistanceM);
    }

    private static float Distance(Vector3 a, Vector3 b) =>
        MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
}

/// <summary>A block or item, its reference position, and how far a queried point is from it.</summary>
public sealed record MapObject(string Name, bool IsItem, Vector3 Position, float DistanceM);
