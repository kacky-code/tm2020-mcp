using System.Text.Json;

namespace Tm2020Mcp.Nadeo;

/// <summary>What one fetch did. <see cref="MapsLeft"/> counts maps still to do, failures included.</summary>
public sealed record GhostFetchReport(
    int MapsFetched,
    int MapsAlreadyCached,
    int MapsLeft,
    int GhostsDownloaded,
    int GhostsSecret,
    IReadOnlyList<string> Failures);

/// <summary>
/// Downloads the official top-N ghosts of maps into a local cache, one folder per map UID:
/// <c>001.Ghost.Gbx</c> for first place and so on, and <c>records.json</c> once the map is complete.
/// A later run skips complete maps, so a long download resumes where it stopped. The cache holds
/// player data: it stays local and out of git.
/// </summary>
public sealed class LeaderboardGhosts(NadeoClient nadeo)
{
    private const string RecordsFile = "records.json";
    private const string MapIdsFile = "map-ids.json";

    /// <summary>A record behind the map's secret threshold reports this time and no usable ghost.</summary>
    private const long SecretTime = uint.MaxValue;

    /// <summary>Map UIDs per id lookup. Nadeo refuses URLs of 8,220 characters or more.</summary>
    private const int UidsPerLookup = 100;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public async Task<GhostFetchReport> FetchAsync(
        IReadOnlyList<string> mapUids,
        string cacheDir,
        int top,
        int maxMaps,
        CancellationToken ct)
    {
        Directory.CreateDirectory(cacheDir);
        var pending = mapUids.Distinct().Where(uid => !IsComplete(cacheDir, uid)).ToList();
        var batch = pending.Take(maxMaps).ToList();
        var mapIds = await MapIdsAsync(batch, cacheDir, ct);

        int fetched = 0, downloaded = 0, secret = 0;
        var failures = new List<string>();
        foreach (var uid in batch)
        {
            if (!mapIds.TryGetValue(uid, out var mapId))
            {
                failures.Add($"{uid}: Nadeo does not know this map.");
                continue;
            }

            try
            {
                var (got, hidden) = await FetchMapAsync(uid, mapId, Path.Combine(cacheDir, uid), top, ct);
                fetched++;
                downloaded += got;
                secret += hidden;
            }
            catch (HttpRequestException ex)
            {
                failures.Add($"{uid}: {ex.Message}");
            }
        }

        return new GhostFetchReport(fetched, mapUids.Distinct().Count() - pending.Count, pending.Count - fetched, downloaded, secret, failures);
    }

    private async Task<(int Downloaded, int Secret)> FetchMapAsync(string uid, string mapId, string dir, int top, CancellationToken ct)
    {
        var leaderboard = await nadeo.GetJsonAsync(
            NadeoClient.LiveAudience,
            new Uri($"{NadeoClient.LiveHost}/api/token/leaderboard/group/Personal_Best/map/{uid}/top?length={top}&onlyWorld=true"),
            ct);
        var places = leaderboard.TryGetProperty("tops", out var tops) && tops.GetArrayLength() > 0
            ? tops[0].GetProperty("top").EnumerateArray()
                .Select(p => (Account: p.GetProperty("accountId").GetString()!, Position: p.GetProperty("position").GetInt32()))
                .ToList()
            : [];

        var records = new Dictionary<string, (long Time, string Url)>();
        if (places.Count > 0)
        {
            var list = await nadeo.GetJsonAsync(
                NadeoClient.CoreAudience,
                new Uri($"{NadeoClient.CoreHost}/v2/mapRecords/by-account/?accountIdList={string.Join(',', places.Select(p => p.Account))}&mapId={mapId}"),
                ct);
            foreach (var r in list.EnumerateArray())
                records[r.GetProperty("accountId").GetString()!] = (r.GetProperty("recordScore").GetProperty("time").GetInt64(), r.GetProperty("url").GetString()!);
        }

        Directory.CreateDirectory(dir);
        int downloaded = 0, secret = 0;
        var entries = new List<object>();
        foreach (var (account, position) in places.OrderBy(p => p.Position))
        {
            if (!records.TryGetValue(account, out var record))
                continue;

            var file = $"{position:000}.Ghost.Gbx";
            var bytes = record.Time == SecretTime ? null : await nadeo.DownloadAsync(new Uri(record.Url), ct);
            if (bytes is null)
            {
                secret++;
                entries.Add(new { position, accountId = account, timeMs = (long?)null, file = (string?)null, secret = true });
                continue;
            }

            await File.WriteAllBytesAsync(Path.Combine(dir, file), bytes, ct);
            downloaded++;
            entries.Add(new { position, accountId = account, timeMs = (long?)record.Time, file = (string?)file, secret = false });
        }

        var done = new { mapUid = uid, mapId, top, fetchedAt = DateTimeOffset.UtcNow, records = entries };
        await File.WriteAllTextAsync(Path.Combine(dir, RecordsFile), JsonSerializer.Serialize(done, Indented), ct);
        return (downloaded, secret);
    }

    /// <summary>Map UID to Nadeo map id, cached in the cache folder so a resumed run asks only for new maps.</summary>
    private async Task<Dictionary<string, string>> MapIdsAsync(IReadOnlyList<string> uids, string cacheDir, CancellationToken ct)
    {
        var path = Path.Combine(cacheDir, MapIdsFile);
        var known = File.Exists(path)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(path, ct)) ?? []
            : [];

        var missing = uids.Where(uid => !known.ContainsKey(uid)).ToList();
        foreach (var chunk in missing.Chunk(UidsPerLookup))
        {
            var maps = await nadeo.GetJsonAsync(
                NadeoClient.CoreAudience,
                new Uri($"{NadeoClient.CoreHost}/maps/by-uid/?mapUidList={string.Join(',', chunk)}"),
                ct);
            foreach (var map in maps.EnumerateArray())
                known[map.GetProperty("mapUid").GetString()!] = map.GetProperty("mapId").GetString()!;
        }

        if (missing.Count > 0)
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(known, Indented), ct);
        return known;
    }

    private static bool IsComplete(string cacheDir, string uid) =>
        File.Exists(Path.Combine(cacheDir, uid, RecordsFile));
}
