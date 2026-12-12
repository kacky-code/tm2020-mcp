using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;
using Tm2020Mcp.EditorBridge;
using Tm2020Mcp.Ghosts;
using Tm2020Mcp.Maps;
using Tm2020Mcp.Nadeo;

namespace Tm2020Mcp.Tools;

[McpServerToolType]
public sealed class TrackmaniaTools
{
    private readonly OpenPlanetClient _client;
    private readonly MapGbxReader _mapReader = new();
    private readonly BlockDirectionAnalyzer _blockDirections = new();
    private readonly TrackVerifier _trackVerifier = new();
    private readonly Lazy<BlockConnectionModel> _connections = new(BlockConnectionModel.LoadBundled);
    private readonly MotifLearner _motifs = new();
    private readonly MotifStamper _motifStamper = new();
    private readonly MapGbxWriter _mapWriter = new();
    private readonly GhostReader _ghostReader = new();

    public TrackmaniaTools(OpenPlanetClient client)
    {
        _client = client;
    }

    [McpServerTool(Name = "set_openplanet_bridge_url"), Description("Configure the TM2020 OpenPlanet bridge base URL. Defaults to http://127.0.0.1:29100.")]
    public string SetOpenPlanetBridgeUrl(
        [Description("Bridge base URL, for example http://127.0.0.1:29100.")] string url)
    {
        try
        {
            _client.SetBaseUrl(url);
            return $"OpenPlanet bridge URL set to: {url.Trim().TrimEnd('/')}";
        }
        catch (ArgumentException ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [McpServerTool(Name = "get_tm2020_status"), Description("Return current TM2020 OpenPlanet bridge and editor status.")]
    public async Task<string> GetTm2020Status()
    {
        var status = await _client.GetStatusAsync();
        if (status is null)
            return "OpenPlanet bridge not reachable. Check that Trackmania 2020 is running and the TM2020Bridge plugin is loaded.";

        return $"running={status.Running}, editor_base={status.EditorBase}, map_editor={status.MapEditor}";
    }

    [McpServerTool(Name = "autosave_map_editor"), Description("Trigger AutoSave in the current TM2020 map editor via OpenPlanet.")]
    public async Task<string> AutosaveMapEditor()
    {
        var result = await _client.AutosaveMapEditorAsync();
        return result.Success
            ? $"OpenPlanet: map editor autosave triggered.\n{result.Body}"
            : $"OpenPlanet: autosave failed.\n{result.Body}";
    }

    [McpServerTool(Name = "create_map"), Description("Create a new map in the TM2020 editor through the OpenPlanet bridge, optionally place a minimal start/straight/finish track, and optionally save it to disk. The game must be at the main menu with no editor open.")]
    public async Task<string> CreateMap(
        [Description("File name to save the map under, for example \"MCP/dummy.Map.Gbx\". Leave empty to leave the new map open and unsaved.")] string? saveAs = null,
        [Description("Place a minimal start/straight/finish track so the map is more than an empty base.")] bool withTrack = true,
        [Description("Number of straight blocks between start and finish. Ignored when routeLength is set.")] int straightCount = 1,
        [Description("Place a generated turning route of up to this many blocks instead of a straight track. 0 keeps the straight track.")] int routeLength = 0,
        [Description("Seed for the generated route.")] int routeSeed = 1,
        [Description("Chance of taking a curve in a generated route, 0 to 1.")] double turnChance = 0.35,
        [Description("Block palette for a generated route: \"plain\" or \"tricks\".")] string routeStyle = "plain",
        [Description("Direction the track runs: North, East, South, or West.")] string direction = "North",
        [Description("Map coordinate the track starts at, along X.")] int originX = DummyTrackBuilder.DefaultOriginX,
        [Description("Map coordinate the track starts at, along Z.")] int originZ = DummyTrackBuilder.DefaultOriginZ,
        [Description("Engine environment name.")] string environment = "Stadium",
        [Description("Engine decoration name. Picks map size and time of day.")] string decoration = "48x48Screen155Day",
        [Description("Engine map type.")] string mapType = "TrackMania\\TM_Race",
        [Description("How many seconds to wait for the editor to finish loading.")] int waitSeconds = 60)
    {
        if (!DummyTrackBuilder.IsKnownDirection(direction))
            return $"Error: unknown direction '{direction}'. Use North, East, South, or West.";

        if (straightCount < 0)
            return "Error: straightCount cannot be negative.";

        if (!RoutePalette.IsKnownStyle(routeStyle))
            return $"Error: unknown routeStyle '{routeStyle}'. Use 'plain' or 'tricks'.";

        var status = await _client.GetStatusAsync();
        if (status is null)
            return "OpenPlanet bridge not reachable. Check that Trackmania 2020 is running and the TM2020Bridge plugin is loaded.";

        if (status.EditorBase || status.MapEditor)
            return "An editor is already open. Go back to the main menu first: the bridge refuses to swap editors so it cannot discard unsaved work.";

        var steps = new List<string>();

        var created = await _client.CreateMapAsync(new NewMapRequest(environment, decoration, mapType));
        if (!created.Success)
            return $"OpenPlanet: map creation failed.\n{created.Body}";

        steps.Add($"Requested new map: environment={environment}, decoration={decoration}, map_type={mapType}.\n{created.Body}");

        if (!await WaitForMapEditorAsync(waitSeconds))
        {
            steps.Add($"The map editor was still not open after {waitSeconds}s, so nothing else ran. Check that the environment, decoration and map type names are ones this client accepts.");
            return string.Join("\n\n", steps);
        }

        steps.Add("Map editor is open.");

        if (withTrack)
        {
            IReadOnlyList<MapBlockPlacement> blocks;

            if (routeLength > 0)
            {
                var plan = BuildRoute(routeSeed, routeLength, turnChance, originX, originZ, direction, routeStyle);
                var check = _trackVerifier.Verify(plan.Blocks.Select(b => b with { Y = 9 }).ToList(), _connections.Value);

                blocks = plan.ToPlacements();
                steps.Add($"Generated a {plan.Blocks.Count}-block route (seed {routeSeed}), finish={plan.HasFinish}, verified={check.Connected}."
                    + (plan.Notes.Count > 0 ? "\n" + string.Join("\n", plan.Notes) : ""));
            }
            else
            {
                blocks = DummyTrackBuilder.Build(originX, originZ, straightCount, direction);
            }

            var placement = await _client.PlaceMapBlocksAsync(blocks);
            steps.Add(placement.Success
                ? $"Placed {blocks.Count} block(s) from ({originX}, {originZ}) heading {direction}. The bridge reports each block it could not place:\n{placement.Body}"
                : $"Block placement failed.\n{placement.Body}");
        }

        if (!string.IsNullOrWhiteSpace(saveAs))
        {
            var saved = await _client.SaveMapAsAsync(saveAs.Trim());
            steps.Add(saved.Success
                ? $"Saved.\n{saved.Body}"
                : $"Save failed.\n{saved.Body}");
        }
        else
        {
            steps.Add("Left open and unsaved. Pass saveAs to write it to disk, or call autosave_map_editor.");
        }

        return string.Join("\n\n", steps);
    }

    private async Task<bool> WaitForMapEditorAsync(int waitSeconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(1, waitSeconds));

        while (true)
        {
            var status = await _client.GetStatusAsync();
            if (status?.MapEditor == true)
                return true;

            if (DateTime.UtcNow >= deadline)
                return false;

            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    [McpServerTool(Name = "index_map_corpus"), Description("Parse every .Map.Gbx under a folder and learn what the maps are made of: per edition (the first folder under the root, such as KR1), the blocks and items used and by how many maps, spawn and finish placement, spawn-to-finish distance, height drop, map height and author time. Writes the full per-map index as JSON and returns a summary. Needs no running game.")]
    public string IndexMapCorpus(
        [Description("Folder holding the maps, one subfolder per edition.")] string path,
        [Description("Where to write the JSON index. Defaults to corpus-index.json beside the folder. Keep it out of git: the maps belong to their mappers.")] string? outputPath = null,
        [Description("Optional folder of base maps (empty canvases such as No Stadium bases). Blocks found in them count as canvas, not as route vocabulary.")] string? baseMapsPath = null)
    {
        var root = Path.GetFullPath(path);
        if (!Directory.Exists(root))
            return $"Folder not found: {root}";

        if (baseMapsPath is not null && !Directory.Exists(baseMapsPath))
            return $"Base map folder not found: {baseMapsPath}";

        var canvas = baseMapsPath is null
            ? null
            : CorpusIndex.CanvasFrom(MapGbxReader.EnumerateMaps(baseMapsPath).Select(_mapReader.Read));

        var maps = new List<CorpusMap>();
        var failures = new List<string>();
        foreach (var file in MapGbxReader.EnumerateMaps(root))
        {
            try
            {
                maps.Add(new CorpusMap(CorpusIndex.EditionOf(root, file), _mapReader.Read(file)));
            }
            catch (Exception ex)
            {
                failures.Add($"{Path.GetRelativePath(root, file)}: {ex.Message}");
            }
        }

        var index = CorpusIndex.Build(maps, canvas);
        var output = outputPath ?? Path.Combine(Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar)) ?? root, "corpus-index.json");
        File.WriteAllText(output, JsonSerializer.Serialize(index, CorpusJson));

        return $"{index.FormatSummary(failures)}\n\nIndex written to {output}";
    }

    private static readonly JsonSerializerOptions CorpusJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [McpServerTool(Name = "read_ghost_flights"), Description("Read a .Ghost.Gbx or .Replay.Gbx and list every flight of the player's car: takeoff, airtime, horizontal gap, drop, rise, takeoff speed, the gravity fitted to the flight, how it ended (landed, respawned, teleported, run ended) and whether it was free (no top contact, no boost, no slow motion). With the map, each landing names the nearest block or item. Needs no running game. Ghosts hold player data: keep them and this output out of git.")]
    public string ReadGhostFlights(
        [Description("Absolute path to a .Ghost.Gbx or .Replay.Gbx file.")] string path,
        [Description("Optional absolute path to the map the ghost was driven on, to name what each landing hit.")] string? mapPath = null,
        [Description("Hide flights shorter than this, in milliseconds. Bumps over a kerb last 50 to 100 ms.")] int minAirtimeMs = 150)
    {
        if (!File.Exists(path))
            return $"File not found: {path}";
        if (mapPath is not null && !File.Exists(mapPath))
            return $"Map not found: {mapPath}";

        IReadOnlyList<GhostPath> ghosts;
        MapGbxFile? map = null;
        try
        {
            ghosts = _ghostReader.Read(path);
            if (mapPath is not null)
                map = _mapReader.Read(mapPath);
        }
        catch (Exception ex)
        {
            return $"Could not parse: {ex.GetType().Name} {ex.Message}";
        }

        var report = new StringBuilder();
        for (var g = 0; g < ghosts.Count; g++)
        {
            var ghost = ghosts[g];
            report.AppendLine($"{Path.GetFileName(path)} ghost {g}: map {ghost.MapUid}, race {ghost.RaceTimeMs?.ToString() ?? "unfinished"} ms, {ghost.Samples.Count} samples, {ghost.RespawnTimesMs.Count} respawns");
            if (ghost.Unreadable is not null)
            {
                report.AppendLine($"  Unreadable: {ghost.Unreadable}");
                continue;
            }
            if (map is not null && map.Uid is not null && ghost.MapUid != map.Uid)
                report.AppendLine($"  The ghost was driven on {ghost.MapUid}, not on the map given ({map.Uid}); landings are not matched.");

            var flights = Flights.Find(ghost);
            var shown = flights.Where(f => f.AirtimeMs >= minAirtimeMs).ToList();
            report.AppendLine($"  {flights.Count} flights, {flights.Count(f => f.Free && f.End == FlightEnd.Landed)} free and landed; {shown.Count} last at least {minAirtimeMs} ms:");
            report.AppendLine("   takeoff ms  air ms   gap m  drop m  rise m   km/h   g m/s²  end         free  landed near");
            foreach (var f in shown)
            {
                var near = map is not null && ghost.MapUid == map.Uid && f.End == FlightEnd.Landed && map.NearestTo(f.Landing) is { } o
                    ? $"{o.Name} ({o.DistanceM:0.0} m{(o.IsItem ? ", item" : "")})"
                    : "";
                report.AppendLine($"   {f.TakeoffMs,10} {f.AirtimeMs,7} {f.Gap,7:0.0} {f.Drop,7:0.0} {f.Rise,7:0.0} {f.TakeoffSpeedKmh,6:0} {f.GravityMs2?.ToString("0.0") ?? "-",8}  {f.End,-10}  {(f.Free ? "yes" : "no"),-4}  {near}");
            }
        }

        return report.ToString();
    }

    [McpServerTool(Name = "index_ghost_flights"), Description("Read every ghost and replay under a folder, find the flights, and build the jump envelope: what humans land (free, landed, open-air flights of at least minAirtimeMs). Reports gap, drop, rise, airtime and takeoff speed, the reach per takeoff speed, and jumps per edition. With mapsCsv, only maps in it count. Writes every flight as JSON (map UID and numbers only). Exclude TAS runs: they are not human. Needs no running game.")]
    public string IndexGhostFlights(
        [Description("Folder of .Ghost.Gbx / .Replay.Gbx files, searched recursively. A fetch_map_ghosts cache works as is.")] string path,
        [Description("Optional CSV with mapUid and edition columns, such as KackyGG's tools/MapAnalysis/kr-maps.csv, to count jumps per edition.")] string? mapsCsv = null,
        [Description("Where to write the flights JSON. Defaults to ghost-flights.json beside the folder. Keep it out of git.")] string? outputPath = null,
        [Description("Shortest airtime that counts as a jump, in milliseconds.")] int minAirtimeMs = 300,
        [Description("Skip files whose name starts with this, case-insensitive. TAS replays in the tmanitcheat corpus start with \"tas\".")] string? excludeFilePrefix = "tas",
        [Description("Comma-separated folder names to skip entirely, such as folders that hold only TAS runs.")] string? excludeFolders = null)
    {
        var root = Path.GetFullPath(path);
        if (!Directory.Exists(root))
            return $"Folder not found: {root}";

        var editions = new Dictionary<string, string>();
        if (mapsCsv is not null)
        {
            if (!File.Exists(mapsCsv))
                return $"Maps CSV not found: {mapsCsv}";
            var lines = File.ReadAllLines(mapsCsv);
            var header = lines[0].Split(',');
            int uidColumn = Array.IndexOf(header, "mapUid"), editionColumn = Array.IndexOf(header, "edition");
            if (uidColumn < 0 || editionColumn < 0)
                return $"{mapsCsv} needs mapUid and edition columns.";
            foreach (var cells in lines.Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')))
                editions[cells[uidColumn]] = $"KR{cells[editionColumn]}";
        }

        var skipFolders = (excludeFolders ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var flights = new List<EnvelopeFlight>();
        int ghosts = 0, unreadable = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*.Gbx", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith(".Map.Gbx", StringComparison.OrdinalIgnoreCase)
                || (excludeFilePrefix is { Length: > 0 } && name.StartsWith(excludeFilePrefix, StringComparison.OrdinalIgnoreCase))
                || Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar).SkipLast(1).Any(skipFolders.Contains))
                continue;

            try
            {
                foreach (var ghost in _ghostReader.Read(file))
                {
                    ghosts++;
                    var uid = ghost.MapUid ?? "";
                    flights.AddRange(Flights.Find(ghost).Select(f => new EnvelopeFlight(uid, editions.GetValueOrDefault(uid), f)));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                unreadable++;
            }
        }

        var output = outputPath ?? Path.Combine(Path.GetDirectoryName(root) ?? root, "ghost-flights.json");
        File.WriteAllText(output, JsonSerializer.Serialize(flights, CorpusJson));

        var counted = editions.Count == 0 ? flights : flights.Where(f => f.Edition is not null).ToList();
        var envelope = JumpEnvelope.Build(counted, minAirtimeMs);
        var report = new StringBuilder();
        report.AppendLine($"{ghosts} ghosts ({unreadable} files unreadable), {envelope.Flights} flights, {envelope.Jumps} jumps: free, landed, open air ({JumpEnvelope.OpenAirGravityLow}-{JumpEnvelope.OpenAirGravityHigh} m/s²), at least {minAirtimeMs} ms.");
        if (counted.Count < flights.Count)
            report.AppendLine($"Only maps in {Path.GetFileName(mapsCsv)} count; {flights.Count - counted.Count} flights on other maps were left out.");
        report.AppendLine($"Jumps per edition: {string.Join(", ", envelope.JumpsByEdition.OrderBy(e => e.Key).Select(e => $"{e.Key} {e.Value}"))}");
        report.AppendLine("                 p10     p50     p90     max");
        void Row(string label, Distribution? d) =>
            report.AppendLine(d is null ? $"{label,-14} -" : $"{label,-14} {d.P10,7:0.0} {d.P50,7:0.0} {d.P90,7:0.0} {d.Max,7:0.0}");
        Row("gap m", envelope.Gap);
        Row("drop m", envelope.Drop);
        Row("rise m", envelope.Rise);
        Row("airtime ms", envelope.AirtimeMs);
        Row("takeoff km/h", envelope.TakeoffKmh);
        report.AppendLine("Reach by takeoff speed (gap and drop in m):");
        report.AppendLine("  km/h       jumps  gap p50  gap p90  gap max  drop p50  drop p90");
        foreach (var bin in envelope.ReachBySpeed)
            report.AppendLine($"  {bin.FromKmh,4}-{bin.ToKmh,-4} {bin.Count,7} {bin.Gap.P50,8:0.0} {bin.Gap.P90,8:0.0} {bin.Gap.Max,8:0.0} {bin.Drop.P50,9:0.0} {bin.Drop.P90,9:0.0}");
        report.AppendLine($"Flights written to {output}");
        return report.ToString();
    }

    /// <summary>Nadeo asks every client to name the project and a contact.</summary>
    private const string NadeoUserAgent = "tm2020-mcp / kacky.gg";

    [McpServerTool(Name = "fetch_map_ghosts"), Description("Download the official top-N ghosts of maps from Nadeo into a local cache, one folder per map UID, for read_ghost_flights. Resumes: complete maps are skipped, so call it again until no maps are left. Sends at most one request per second per Nadeo host. Needs the Nadeo service account in the environment (Nadeo__ServiceAccountLogin, Nadeo__ServiceAccountPassword). The cache holds player data: keep it out of git.")]
    public async Task<string> FetchMapGhosts(
        [Description("Folder for the cache. Keep it outside the repository.")] string cacheDir,
        [Description("Map UIDs, comma-separated. Either this or mapsCsv.")] string? mapUids = null,
        [Description("A CSV with a mapUid column, such as KackyGG's tools/MapAnalysis/kr-maps.csv. Either this or mapUids.")] string? mapsCsv = null,
        [Description("Ghosts per map, from first place down. Nadeo returns at most 100.")] int top = 20,
        [Description("Maps to handle in this call. One map with top 20 takes about 25 seconds.")] int maxMaps = 10,
        CancellationToken ct = default)
    {
        if (NadeoCredentials.FromEnvironment() is not { } credentials)
            return $"Set {NadeoCredentials.LoginVariable} and {NadeoCredentials.PasswordVariable} in the environment first.";
        if (top is < 1 or > 100)
            return "top must be between 1 and 100.";

        IReadOnlyList<string> uids;
        if (mapUids is not null)
        {
            uids = mapUids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        else if (mapsCsv is not null && File.Exists(mapsCsv))
        {
            var lines = await File.ReadAllLinesAsync(mapsCsv, ct);
            var column = Array.IndexOf(lines[0].Split(','), "mapUid");
            if (column < 0)
                return $"{mapsCsv} has no mapUid column.";
            uids = lines.Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')[column]).ToArray();
        }
        else
        {
            return "Give mapUids or an existing mapsCsv.";
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var report = await new LeaderboardGhosts(new NadeoClient(http, credentials, NadeoUserAgent))
            .FetchAsync(uids, cacheDir, top, maxMaps, ct);

        var text = new StringBuilder();
        text.AppendLine($"{report.MapsFetched} maps fetched, {report.MapsAlreadyCached} already cached, {report.MapsLeft} left.");
        text.AppendLine($"{report.GhostsDownloaded} ghosts downloaded, {report.GhostsSecret} behind a secret threshold.");
        foreach (var failure in report.Failures)
            text.AppendLine($"Failed: {failure}");
        return text.ToString();
    }

    [McpServerTool(Name = "inspect_map_gbx"), Description("Read a .Map.Gbx from disk and list its blocks with coordinates and directions. Needs no running game. Free blocks carry an absolute rotation instead of a grid direction and are marked as such.")]
    public string InspectMapGbx(
        [Description("Absolute path to a .Map.Gbx file.")] string path,
        [Description("Optional case-insensitive substring to filter block names, for example \"RoadTech\".")] string? nameFilter = null,
        [Description("Maximum number of blocks to list.")] int limit = 200)
    {
        if (!File.Exists(path))
            return $"File not found: {path}";

        MapGbxFile map;
        try
        {
            map = _mapReader.Read(path);
        }
        catch (Exception ex)
        {
            return $"Could not parse {Path.GetFileName(path)}: {ex.GetType().Name} {ex.Message}";
        }

        var blocks = map.Blocks
            .Where(b => nameFilter is null || b.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(b => b.Name, StringComparer.Ordinal)
            .ThenBy(b => b.X)
            .ThenBy(b => b.Z)
            .ToList();

        var report = new StringBuilder();
        report.AppendLine($"{map.FileName}: name={map.MapName} size={map.Size} deco={map.Decoration}");
        report.AppendLine($"{map.Blocks.Count} blocks ({map.FreeBlockCount} free, {map.TiltedBlockCount} tilted), {blocks.Count} matched.");
        report.AppendLine();

        foreach (var block in blocks.Take(limit))
        {
            if (block is { IsFree: true, Position: { } position })
            {
                // A free block's grid coord is <-1, 0, -1>; its geometry is the world
                // position and rotation, and half of a modern map lives there.
                var tilt = block.IsTilted ? " TILTED" : "";
                report.AppendLine($"  {block.Name,-32} FREE pos={position} rot={block.Rotation}{tilt}");
            }
            else
            {
                report.AppendLine($"  {block.Name,-32} <{block.X}, {block.Y}, {block.Z}> dir={block.Direction}");
            }
        }

        if (blocks.Count > limit)
            report.AppendLine($"  ... {blocks.Count - limit} more not shown.");

        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "analyze_map_block_directions"), Description("Derive what a block direction means in world coordinates by counting neighbours across a corpus of maps. Point it at a file or a directory. This answers questions the editor API cannot: PlaceBlock reports whether a block fits, never whether the road connects.")]
    public string AnalyzeMapBlockDirections(
        [Description("Absolute path to a .Map.Gbx file or a directory of them (searched recursively).")] string path,
        [Description("Optional case-insensitive substring to filter block names, for example \"RoadTech\".")] string? nameFilter = null,
        [Description("Ignore (block, direction) pairs seen fewer times than this.")] int minimumSamples = 5)
    {
        var paths = MapGbxReader.EnumerateMaps(path);
        if (paths.Count == 0)
            return $"No .Map.Gbx files found at: {path}";

        var maps = new List<IReadOnlyList<MapBlock>>();
        var failures = new List<string>();

        foreach (var mapPath in paths)
        {
            try
            {
                maps.Add(_mapReader.Read(mapPath).Blocks);
            }
            catch (Exception ex)
            {
                failures.Add($"{Path.GetFileName(mapPath)}: {ex.GetType().Name}");
            }
        }

        var observations = _blockDirections.Analyze(maps, nameFilter, minimumSamples);

        var report = new StringBuilder();
        report.AppendLine($"Parsed {maps.Count} of {paths.Count} map(s).");
        if (failures.Count > 0)
            report.AppendLine($"Skipped {failures.Count}: {string.Join(", ", failures.Take(5))}{(failures.Count > 5 ? ", ..." : "")}");
        report.AppendLine();
        report.AppendLine(BlockDirectionAnalyzer.Format(observations));

        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "verify_map_track"), Description("Walk a saved .Map.Gbx from its start block to check the road actually connects to the finish. The bridge cannot answer this: a track laid in the wrong direction places cleanly and reports nothing but successes.")]
    public string VerifyMapTrack(
        [Description("Absolute path to a .Map.Gbx file.")] string path)
    {
        if (!File.Exists(path))
            return $"File not found: {path}";

        try
        {
            var map = _mapReader.Read(path);
            return $"{map.FileName}: {TrackVerifier.Format(_trackVerifier.Verify(map.Blocks, _connections.Value))}";
        }
        catch (Exception ex)
        {
            return $"Could not parse {Path.GetFileName(path)}: {ex.GetType().Name} {ex.Message}";
        }
    }

    [McpServerTool(Name = "generate_track_plan"), Description("Generate a connected, turning route from block shapes learned out of real maps, and verify it before it ever touches the game. Returns a block plan; create_map can place it. This makes a track that connects, not a good or hard one.")]
    public string GenerateTrackPlan(
        [Description("Seed. The same seed always gives the same route.")] int seed = 1,
        [Description("Maximum number of blocks between start and finish.")] int length = 12,
        [Description("Chance of taking a curve rather than continuing straight, 0 to 1.")] double turnChance = 0.35,
        [Description("Map coordinate the route starts at, along X.")] int originX = 24,
        [Description("Map coordinate the route starts at, along Z.")] int originZ = 8,
        [Description("Direction the start block faces: North, East, South or West.")] string direction = "North",
        [Description("Block palette: \"plain\" for tech road only, \"tricks\" to mix in turbo, no-engine, reset and ice/bump/water/dirt surfaces.")] string style = "plain")
    {
        if (!DummyTrackBuilder.IsKnownDirection(direction))
            return $"Error: unknown direction '{direction}'. Use North, East, South, or West.";

        if (!RoutePalette.IsKnownStyle(style))
            return $"Error: unknown style '{style}'. Use 'plain' or 'tricks'.";

        var plan = BuildRoute(seed, length, turnChance, originX, originZ, direction, style);
        var verification = _trackVerifier.Verify(
            plan.Blocks.Select(b => b with { Y = 9 }).ToList(),
            _connections.Value);

        var report = new StringBuilder();
        report.AppendLine($"{plan.Blocks.Count} blocks, finish={plan.HasFinish}, verified={verification.Connected}");

        foreach (var note in plan.Notes)
            report.AppendLine($"note: {note}");

        if (!verification.Connected)
            report.AppendLine($"verifier: {verification.Failure}");

        report.AppendLine();
        foreach (var group in plan.Blocks.GroupBy(b => b.Name).OrderByDescending(g => g.Count()))
            report.AppendLine($"  {group.Count(),3}x {group.Key}");

        report.AppendLine();
        foreach (var block in plan.Blocks)
            report.AppendLine($"  {block.Name,-26} <{block.X}, {block.Z}> dir={block.Direction}");

        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "learn_map_block_connections"), Description("Learn which neighbouring cells each block connects to, by counting neighbours across a corpus of maps. Writes the model as JSON. This is how the bundled road-family model was produced.")]
    public string LearnMapBlockConnections(
        [Description("Absolute path to a directory of .Map.Gbx files (searched recursively).")] string path,
        [Description("Optional path to write the model JSON to.")] string? outputPath = null,
        [Description("Ignore blocks seen fewer times than this.")] int minimumSamples = 20,
        [Description("Restrict to one block family by name prefix, for example \"Road\".")] string? namePrefix = "Road",
        [Description("Restrict to one block variant. The bridge places variant 0, and a curve's variant changes its shape.")] int variant = 0)
    {
        var paths = MapGbxReader.EnumerateMaps(path);
        if (paths.Count == 0)
            return $"No .Map.Gbx files found at: {path}";

        var maps = new List<IReadOnlyList<MapBlock>>();
        var failed = 0;

        foreach (var mapPath in paths)
        {
            try { maps.Add(_mapReader.Read(mapPath).Blocks); }
            catch { failed++; }
        }

        var model = BlockConnectionModel.Learn(maps, minimumSamples, variant: variant, namePrefix: namePrefix);
        var json = model.ToJson();

        if (outputPath is not null)
            File.WriteAllText(outputPath, json);

        var report = new StringBuilder();
        report.AppendLine($"Parsed {maps.Count} of {paths.Count} map(s){(failed > 0 ? $", {failed} unreadable" : "")}.");
        report.AppendLine($"Learned {model.EntryCount} (block, direction) entries.");
        report.AppendLine(outputPath is not null ? $"Written to {outputPath}." : "Not written to disk; pass outputPath to keep it.");

        return report.ToString().TrimEnd();
    }

    private RoutePlan BuildRoute(
        int seed,
        int length,
        double turnChance,
        int originX,
        int originZ,
        string direction,
        string style = "plain") =>
        new RouteBuilder(_connections.Value).Build(new RouteRequest(
            Seed: seed,
            Length: length,
            TurnChance: turnChance,
            OriginX: originX,
            OriginZ: originZ,
            Direction: direction,
            Style: style));

    [McpServerTool(Name = "learn_map_motif"), Description("Learn a multi-block structure - a loop, a reset-gate run, a scenery cluster - by measuring what sits around an anchor block across a corpus of maps. Some things in Trackmania are a shape, not a block: a loop is a five-wide wall over a base row with a support underneath.")]
    public string LearnMapMotif(
        [Description("Absolute path to a .Map.Gbx file or a directory of them.")] string path,
        [Description("Anchor block name, for example PlatformTechLoopStart or GateSpecialReset.")] string anchor,
        [Description("How far to look horizontally, in cells.")] int radius = 2,
        [Description("Share of anchor sightings an offset must reach to join the motif, 0 to 1.")] double threshold = 0.5,
        [Description("Optional path to write the motif JSON to, for stamp_map_motif.")] string? outputPath = null,
        [Description("Comma-separated block name prefixes to ignore. Defaults to DecoWall, the engine's own scenery layer, which the editor refuses to place by name.")] string? excludePrefixes = null)
    {
        var paths = MapGbxReader.EnumerateMaps(path);
        if (paths.Count == 0)
            return $"No .Map.Gbx files found at: {path}";

        var maps = new List<IReadOnlyList<MapBlock>>();
        foreach (var mapPath in paths)
        {
            try { maps.Add(_mapReader.Read(mapPath).Blocks); }
            catch { /* reported by count below */ }
        }

        var excluded = excludePrefixes?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var motif = _motifs.Learn(maps, anchor, radius, threshold: threshold, excludePrefixes: excluded);

        if (outputPath is not null && motif.Samples > 0)
            File.WriteAllText(outputPath, motif.ToJson());

        var report = new StringBuilder();
        report.AppendLine($"Parsed {maps.Count} of {paths.Count} map(s).");
        report.AppendLine(MotifLearner.Format(motif));

        if (outputPath is not null && motif.Samples > 0)
            report.AppendLine($"\nWritten to {outputPath}.");

        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "stamp_map_motif"), Description("Place a learned motif into the open map editor, rotated to face a direction. Checks the whole footprint for collisions first: a loop missing two of its five wall pieces is worse than no loop.")]
    public async Task<string> StampMapMotif(
        [Description("Path to a motif JSON written by learn_map_motif.")] string motifPath,
        [Description("Map coordinate to place the anchor at, along X.")] int x,
        [Description("Map coordinate to place the anchor at, along Z.")] int z,
        [Description("Height to place the anchor at. Ground level in a 48x48Screen155Day map is 9.")] int y = 9,
        [Description("Direction the motif faces: North, East, South or West.")] string direction = "North",
        [Description("Drop motif blocks weaker than this share of anchor sightings.")] double minimumSupport = 0.5,
        [Description("Report what would be placed without touching the game.")] bool dryRun = false)
    {
        if (!File.Exists(motifPath))
            return $"File not found: {motifPath}";

        if (!DummyTrackBuilder.IsKnownDirection(direction))
            return $"Error: unknown direction '{direction}'. Use North, East, South, or West.";

        BlockMotif motif;
        try
        {
            motif = BlockMotif.FromJson(await File.ReadAllTextAsync(motifPath));
        }
        catch (Exception ex)
        {
            return $"Could not read the motif: {ex.GetType().Name} {ex.Message}";
        }

        var stamp = _motifStamper.Stamp(motif, x, y, z, direction, minimumSupport: minimumSupport);
        var report = new StringBuilder();
        report.AppendLine($"{motif.Anchor} facing {direction} at <{x}, {y}, {z}>:");
        report.AppendLine(MotifStamper.Format(stamp));

        if (dryRun)
        {
            report.AppendLine();
            foreach (var block in stamp.Blocks)
                report.AppendLine($"  {block.Name,-28} <{block.X}, {block.Y}, {block.Z}> dir={block.Direction}");

            return report.ToString().TrimEnd();
        }

        if (stamp.Blocks.Count == 0)
            return report.ToString().TrimEnd();

        var status = await _client.GetStatusAsync();
        if (status is null)
            return "OpenPlanet bridge not reachable. Check that TM2020Bridge is loaded.";

        if (!status.MapEditor)
            return "OpenPlanet bridge is running, but the map editor is not open.";

        var placement = await _client.PlaceMapBlocksAsync(stamp.ToPlacements());
        report.AppendLine();
        report.AppendLine(placement.Success
            ? $"Bridge reports:\n{placement.Body}"
            : $"Placement failed.\n{placement.Body}");

        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "write_map"), Description("Build a new map file with no game running: a base map (an empty canvas such as a No Stadium base) plus a spawn, a finish and items copied from a donor map, with only the item models used embedded. Moving items keep their motion. The map gets the name given and a new UID; read back from the saved file. A generated map still needs a person to drive and validate it in the editor.")]
    public string WriteMap(
        [Description("Absolute path to the base map. It is never modified.")] string basePath,
        [Description("Absolute path to the donor map that supplies the spawn block, the finish pieces and the item models. It is never modified.")] string donorPath,
        [Description("Absolute path to write the new map to.")] string outputPath,
        [Description("The new map's name.")] string mapName,
        [Description("Optional spawn as a grid cell: {\"x\":10,\"y\":10,\"z\":10,\"direction\":\"North\"}. Uses the donor's grid spawn block.")] string? spawnJson = null,
        [Description("Optional finish: {\"x\":600,\"y\":8,\"z\":600}, where the minimum corner of the donor's free finish pieces goes, in world units.")] string? finishJson = null,
        [Description("Optional items: [{\"model\":\"Folder\\\\Name.Item.Gbx\",\"x\":400,\"y\":40,\"z\":400,\"yaw\":0,\"pitch\":0,\"roll\":0,\"phase\":\"None\"}]. World units, degrees; phase None or One8th to Seven8th. The donor must place and embed each model.")] string? itemsJson = null)
    {
        foreach (var (label, file) in new[] { ("Base map", basePath), ("Donor map", donorPath) })
            if (!File.Exists(file))
                return $"{label} not found: {file}";

        MapComposition composition;
        try
        {
            composition = new MapComposition(
                basePath,
                donorPath,
                outputPath,
                mapName,
                spawnJson is null ? null : JsonSerializer.Deserialize<SpawnCell>(spawnJson, FreeBlockJson),
                finishJson is null ? null : JsonSerializer.Deserialize<Vector3>(finishJson, FreeBlockJson),
                itemsJson is null ? [] : JsonSerializer.Deserialize<ComposedItem[]>(itemsJson, FreeBlockJson) ?? []);
        }
        catch (JsonException ex)
        {
            return $"Could not read the JSON: {ex.Message}";
        }

        ComposedMap result;
        try
        {
            result = new MapComposer().Compose(composition);
        }
        catch (ArgumentException ex)
        {
            return $"Error: {ex.Message}";
        }

        var map = result.Map;
        var summary = MapSummary.Of(new CorpusMap("", map), new HashSet<string>());
        var report = new StringBuilder();
        report.AppendLine($"Wrote {result.Path}: \"{map.MapName}\", uid {map.Uid}.");
        report.AppendLine($"{map.Blocks.Count} blocks ({map.Blocks.Count(b => b.IsStart)} spawn, {map.Blocks.Count(b => b.IsFinish)} finish pieces), {map.Items.Count} items, {summary.Movers} moving.");
        foreach (var mover in summary.MoverModels)
            report.AppendLine($"  {mover.Placed} x {mover.Name}: {mover.Motion}");
        report.AppendLine("Open it in the editor, drive it and validate it: nothing here can tell whether the route is finishable.");
        return report.ToString().TrimEnd();
    }

    [McpServerTool(Name = "write_free_blocks"), Description("Write free blocks into a copy of a .Map.Gbx, at explicit world positions and rotations, with no game running. This is the only way to place geometry the editor plugin API cannot express: every placement method it exposes takes a grid coordinate and a cardinal direction, while roughly half the blocks in a map like Deep Dip sit off the grid at arbitrary angles.")]
    public string WriteFreeBlocks(
        [Description("Absolute path to the .Map.Gbx to use as the base. It is never modified. Save an empty map from the editor once and reuse it.")] string sourcePath,
        [Description("Absolute path to write the result to. Must differ from the source.")] string outputPath,
        [Description("JSON array of blocks: [{\"name\":\"PlatformIceWallStraight\",\"x\":768,\"y\":80,\"z\":768,\"yaw\":45,\"pitch\":0,\"roll\":-90}]. Positions are world units unless cells is true; angles are degrees.")] string blocksJson,
        [Description("Treat x/y/z as grid cells rather than world units. A cell is 32 wide and 8 tall.")] bool cells = false)
    {
        if (!File.Exists(sourcePath))
            return $"Source map not found: {sourcePath}";

        FreeBlockRequest[]? requested;
        try
        {
            requested = JsonSerializer.Deserialize<FreeBlockRequest[]>(blocksJson, FreeBlockJson);
        }
        catch (JsonException ex)
        {
            return $"Could not read blocksJson: {ex.Message}";
        }

        if (requested is null || requested.Length == 0)
            return "blocksJson held no blocks.";

        var placements = requested
            .Select(b => cells
                ? FreeBlockPlacement.AtCell(b.Name, b.X, b.Y, b.Z, b.Yaw, b.Pitch, b.Roll)
                : new FreeBlockPlacement(b.Name, b.X, b.Y, b.Z, b.Yaw, b.Pitch, b.Roll))
            .ToArray();

        MapGbxWriteResult result;
        try
        {
            result = _mapWriter.AddFreeBlocks(sourcePath, outputPath, placements);
        }
        catch (Exception ex)
        {
            return $"Write failed: {ex.GetType().Name} {ex.Message}";
        }

        var report = new StringBuilder();
        report.AppendLine($"{result.Path}");
        report.AppendLine($"{result.BlocksBefore} blocks in, {result.BlocksAfter} out ({result.Added} added, {result.FreeBlocks} free in total).");
        report.AppendLine("Read back from the saved file:");

        foreach (var block in result.Written.Take(20))
        {
            var rotation = block.Rotation ?? new Vector3(0, 0, 0);
            report.AppendLine($"  {block.Name,-28} pos={block.Position} "
                + $"yaw={rotation.X * 180 / MathF.PI:0.#}° pitch={rotation.Y * 180 / MathF.PI:0.#}° roll={rotation.Z * 180 / MathF.PI:0.#}°"
                + (block.IsTilted ? " TILTED" : ""));
        }

        if (result.Written.Count > 20)
            report.AppendLine($"  ... {result.Written.Count - 20} more.");

        report.AppendLine();
        report.AppendLine("Parsing the file back is not proof the game accepts it. Open the map in Trackmania to confirm.");

        return report.ToString().TrimEnd();
    }

    private sealed record FreeBlockRequest(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("x")] float X,
        [property: JsonPropertyName("y")] float Y,
        [property: JsonPropertyName("z")] float Z,
        [property: JsonPropertyName("yaw")] float Yaw = 0,
        [property: JsonPropertyName("pitch")] float Pitch = 0,
        [property: JsonPropertyName("roll")] float Roll = 0);

    private static readonly JsonSerializerOptions FreeBlockJson = new() { PropertyNameCaseInsensitive = true };

    [McpServerTool(Name = "remove_map_block"), Description("Remove one grid block from the open map editor. Reports what was there before it went, and optionally probes what the engine does to a block handle it has just deleted.")]
    public async Task<string> RemoveMapBlock(
        [Description("Map coordinate along X.")] int x,
        [Description("Map coordinate along Z.")] int z,
        [Description("Height. A negative value scans the column and takes whatever is stacked there.")] int y = -1,
        [Description("Read engine state off the deleted block's handle afterwards. This answers whether the engine clears block units and whether GetBlock still returns the same handle, and it is the kind of read that can crash the client. Use a scratch map.")] bool probe = false)
    {
        var status = await _client.GetStatusAsync();
        if (status is null)
            return "OpenPlanet bridge not reachable. Check that TM2020Bridge is loaded.";

        if (!status.MapEditor)
            return "OpenPlanet bridge is running, but the map editor is not open.";

        var result = await _client.RemoveMapBlocksAsync([new MapBlockRemoval(x, z, y)], probe);

        return result.Success
            ? $"OpenPlanet: remove requested at ({x}, {y}, {z}).\n{result.Body}"
            : $"OpenPlanet: remove failed.\n{result.Body}";
    }
}
