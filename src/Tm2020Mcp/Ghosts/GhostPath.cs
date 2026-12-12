using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Ghosts;

/// <summary>
/// One car sample: race time, world position in metres, speed in km/h, world velocity in m/s, and
/// the contact state flight detection needs. <paramref name="Grounded"/> is GBX.NET's
/// <c>IsGroundContact</c>; <paramref name="TopContact"/> means the car touches something with its
/// top, such as a ceiling; <paramref name="TimeCoef"/> is below 1 in slow motion.
/// </summary>
public readonly record struct GhostSample(
    int TimeMs,
    Vector3 Position,
    float SpeedKmh,
    Vector3 Velocity = default,
    bool Grounded = true,
    bool TopContact = false,
    bool Boosted = false,
    float TimeCoef = 1f);

/// <summary>An event of a recorded entity. A finish event carries the race time in its payload.</summary>
public readonly record struct GhostEvent(int TimeMs, int? RaceTimeMs);

/// <summary>
/// One entity of a ghost's record data, flattened like <see cref="MapBlock"/> so the car-picking
/// rules can be tested without a ghost file. <paramref name="Marker"/> is GBX.NET's <c>U04</c>.
/// </summary>
public sealed record GhostEntity(
    bool IsCar,
    int Marker,
    int SceneId,
    IReadOnlyList<GhostSample> Samples,
    IReadOnlyList<GhostEvent> Events);

/// <summary>
/// The player's car from race start to finish, in race time. <see cref="Unreadable"/> says why
/// there are no samples.
/// </summary>
/// <remarks>
/// The rules for which entity is the player's car are a hand-kept copy of KackyGG map-tool
/// (<c>GhostInspector.PlayerCar</c> and <c>ReplayBuilder.RaceStartShift</c>, KackyGG ee90db5).
/// They were measured there on real server recordings. Change both together.
/// </remarks>
public sealed record GhostPath(
    string? MapUid,
    int? RaceTimeMs,
    IReadOnlyList<GhostSample> Samples,
    IReadOnlyList<int> RespawnTimesMs,
    string? Unreadable)
{
    /// <summary>Cars of other players (ghosts, opponents) carry this marker. The player's car does not.</summary>
    public const int OtherCarMarker = 0x0FF00000;

    /// <param name="entities">The flattened record data, or null when the ghost has none.</param>
    public static GhostPath From(
        string? mapUid,
        int? raceTimeMs,
        IReadOnlyList<GhostEntity>? entities,
        IReadOnlyList<int> respawnTimesMs)
    {
        if (entities is null)
            return new GhostPath(mapUid, raceTimeMs, [], respawnTimesMs, "The ghost has no record data.");

        var (car, reason) = PlayerCar(entities, raceTimeMs);
        var shift = RaceStartShift(entities, raceTimeMs);
        var run = car
            .Select(s => s with { TimeMs = s.TimeMs - shift })
            .Where(s => s.TimeMs >= 0 && (raceTimeMs is not int race || s.TimeMs <= race))
            .ToArray();

        return new GhostPath(mapUid, raceTimeMs, run, respawnTimesMs, reason);
    }

    /// <summary>
    /// The record data also holds entities that are not cars, often with more samples than the car,
    /// so the most sampled entity is the wrong pick. A server recording can hold every player's car;
    /// the player's is the one whose marker is the scene id of the entity holding this ghost's
    /// finish event. A car switch gate starts a new entity with the same marker.
    /// </summary>
    private static (IReadOnlyList<GhostSample> Samples, string? Reason) PlayerCar(
        IReadOnlyList<GhostEntity> entities,
        int? raceTimeMs)
    {
        var cars = entities
            .Where(e => e.IsCar && e.Marker != OtherCarMarker)
            .GroupBy(e => e.Marker)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<GhostSample>)g.SelectMany(e => e.Samples).OrderBy(s => s.TimeMs).ToArray());

        if (FinishEventOwner(entities, raceTimeMs) is int owner && cars.TryGetValue(owner, out var own) && own.Count > 0)
            return (own, null);
        if (cars.Count == 1 && cars.Values.Single().Count > 0)
            return (cars.Values.Single(), null);
        if (cars.Count == 0 || cars.Values.All(c => c.Count == 0))
            return ([], "The record data holds no car samples.");
        return ([], $"The record data holds {cars.Count} cars and no finish event that names the player's.");
    }

    private static int? FinishEventOwner(IReadOnlyList<GhostEntity> entities, int? raceTimeMs) =>
        raceTimeMs is int race
            ? entities.FirstOrDefault(e => e.Events.Any(ev => ev.RaceTimeMs == race))?.SceneId
            : null;

    /// <summary>
    /// A server autosave records from spawn, so its samples sit later than race time by the finish
    /// event's time minus the race time. A ghost without its own finish event starts at the race start.
    /// </summary>
    private static int RaceStartShift(IReadOnlyList<GhostEntity> entities, int? raceTimeMs)
    {
        if (raceTimeMs is not int race)
            return 0;

        int? finish = null;
        foreach (var ev in entities.SelectMany(e => e.Events))
            if (ev.RaceTimeMs == race)
                finish = ev.TimeMs;

        return finish is int f ? Math.Max(0, f - race) : 0;
    }
}
