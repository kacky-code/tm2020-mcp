using System.Net;
using Tm2020Mcp.Nadeo;

namespace Tm2020Mcp.Tests.Nadeo;

public sealed class LeaderboardGhostsTests : IDisposable
{
    private const uint SecretTime = 4294967295;

    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"tm2020-ghosts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cache))
            Directory.Delete(_cache, recursive: true);
    }

    /// <summary>Two maps, A and B, each with a top 2. B's second record sits behind a secret threshold.</summary>
    private static FakeNadeo TwoMaps() => new(request =>
    {
        var url = request.RequestUri!;
        var path = url.AbsolutePath;
        if (path == "/maps/by-uid/")
            return FakeNadeo.Json(url.Query.Replace("?mapUidList=", "").Split(',')
                .Select(uid => new { mapUid = uid, mapId = $"id-{uid}" }).ToArray());
        if (path.StartsWith("/api/token/leaderboard/group/Personal_Best/map/"))
        {
            var uid = path.Split('/')[^2];
            return FakeNadeo.Json(new { tops = new[] { new { top = new[]
            {
                new { accountId = $"{uid}-p1", position = 1, score = 10000 },
                new { accountId = $"{uid}-p2", position = 2, score = 11000 },
            } } } });
        }
        if (path == "/v2/mapRecords/by-account/")
        {
            var map = url.Query.Split("mapId=id-")[1];
            return FakeNadeo.Json(new object[]
            {
                new { accountId = $"{map}-p1", recordScore = new { time = 10000u }, url = $"https://core.trackmania.nadeo.live/mapRecords/{map}1/replay" },
                new { accountId = $"{map}-p2", recordScore = new { time = map == "B" ? SecretTime : 11000u }, url = $"https://core.trackmania.nadeo.live/mapRecords/{map}2/replay" },
            });
        }
        if (url.Host == "core.trackmania.nadeo.live")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        return null;
    });

    [Fact]
    public async Task FetchAsync_DownloadsTheTopGhostsOfEachMap_IntoOneFolderPerMap()
    {
        var nadeo = TwoMaps();

        var report = await new LeaderboardGhosts(nadeo.Client()).FetchAsync(["A"], _cache, top: 2, maxMaps: 10, CancellationToken.None);

        Assert.Equal(1, report.MapsFetched);
        Assert.Equal(2, report.GhostsDownloaded);
        Assert.True(File.Exists(Path.Combine(_cache, "A", "001.Ghost.Gbx")));
        Assert.True(File.Exists(Path.Combine(_cache, "A", "002.Ghost.Gbx")));
        Assert.Contains(nadeo.Requests, r => r.RequestUri!.Query.Contains("length=2") && r.RequestUri.Query.Contains("onlyWorld=true"));
    }

    [Fact]
    public async Task FetchAsync_SkipsAGhostBehindASecretThreshold_WithoutAskingForIt()
    {
        var nadeo = TwoMaps();

        var report = await new LeaderboardGhosts(nadeo.Client()).FetchAsync(["B"], _cache, top: 2, maxMaps: 10, CancellationToken.None);

        Assert.Equal(1, report.GhostsDownloaded);
        Assert.Equal(1, report.GhostsSecret);
        Assert.False(File.Exists(Path.Combine(_cache, "B", "002.Ghost.Gbx")));
        Assert.DoesNotContain(nadeo.Requests, r => r.RequestUri!.AbsolutePath == "/mapRecords/B2/replay");
    }

    [Fact]
    public async Task FetchAsync_ResumesWithoutAskingNadeoAgainForAMapItFinished()
    {
        await new LeaderboardGhosts(TwoMaps().Client()).FetchAsync(["A"], _cache, top: 2, maxMaps: 10, CancellationToken.None);
        var again = TwoMaps();

        var report = await new LeaderboardGhosts(again.Client()).FetchAsync(["A", "B"], _cache, top: 2, maxMaps: 10, CancellationToken.None);

        Assert.Equal(1, report.MapsAlreadyCached);
        Assert.Equal(1, report.MapsFetched);
        Assert.DoesNotContain(again.Requests, r => r.RequestUri!.AbsolutePath.Contains("/map/A/") || r.RequestUri.Query.Contains("id-A"));
    }

    [Fact]
    public async Task FetchAsync_StopsAfterMaxMaps_AndSaysHowManyAreLeft()
    {
        var report = await new LeaderboardGhosts(TwoMaps().Client()).FetchAsync(["A", "B"], _cache, top: 2, maxMaps: 1, CancellationToken.None);

        Assert.Equal(1, report.MapsFetched);
        Assert.Equal(1, report.MapsLeft);
        Assert.False(Directory.Exists(Path.Combine(_cache, "B")));
    }
}
