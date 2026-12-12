using System.Net;
using System.Text;
using System.Text.Json;

namespace Tm2020Mcp.Tests.Nadeo;

public sealed class NadeoClientTests
{
    private static readonly Uri LiveTop = new("https://live-services.trackmania.nadeo.live/api/token/leaderboard/group/Personal_Best/map/uid/top?length=5&onlyWorld=true");
    private static readonly Uri CoreMaps = new("https://prod.trackmania.core.nadeo.online/maps/by-uid/?mapUidList=uid");

    [Fact]
    public async Task GetJsonAsync_LogsInForTheAudienceWithTheServiceAccount_ThenSendsTheNadeoToken()
    {
        var nadeo = new FakeNadeo(_ => FakeNadeo.Json(new { ok = true }));

        await nadeo.Client().GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);

        var login = nadeo.Requests[0];
        Assert.Equal(HttpMethod.Post, login.Method);
        Assert.Equal("https://prod.trackmania.core.nadeo.online/v2/authentication/token/basic", login.RequestUri!.ToString());
        Assert.Equal($"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("svc-login:svc-password"))}", login.Headers.Authorization!.ToString());
        Assert.Equal("NadeoLiveServices", JsonDocument.Parse(nadeo.RequestBodies[0]).RootElement.GetProperty("audience").GetString());

        var call = nadeo.Requests[1];
        Assert.StartsWith("nadeo_v1 t=", call.Headers.Authorization!.ToString());
        Assert.All(nadeo.Requests, r => Assert.Equal("tm2020-mcp / kacky.gg", r.Headers.UserAgent.ToString()));
    }

    [Fact]
    public async Task GetJsonAsync_KeepsOneTokenPerAudienceUntilItExpires()
    {
        var nadeo = new FakeNadeo(_ => FakeNadeo.Json(new { ok = true }));
        var client = nadeo.Client();

        await client.GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);
        await client.GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);
        await client.GetJsonAsync("NadeoServices", CoreMaps, CancellationToken.None);
        nadeo.Now += TimeSpan.FromHours(2);
        await client.GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);

        var logins = nadeo.RequestBodies
            .Where(b => b.Contains("audience"))
            .Select(b => JsonDocument.Parse(b).RootElement.GetProperty("audience").GetString());
        Assert.Equal(["NadeoLiveServices", "NadeoServices", "NadeoLiveServices"], logins);
    }

    [Fact]
    public async Task GetJsonAsync_WaitsForRetryAfter_AndRetriesATooManyRequestsOnce()
    {
        var calls = 0;
        var nadeo = new FakeNadeo(_ =>
        {
            calls++;
            if (calls > 1)
                return FakeNadeo.Json(new { ok = true });
            var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            limited.Headers.Add("Retry-After", "7");
            return limited;
        });

        await nadeo.Client().GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);

        Assert.Equal(2, calls);
        Assert.Contains(TimeSpan.FromSeconds(7), nadeo.Waits);
    }

    [Fact]
    public async Task GetJsonAsync_GivesUp_WhenNadeoRefusesTwice()
    {
        var nadeo = new FakeNadeo(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            nadeo.Client().GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None));
    }

    [Fact]
    public async Task Requests_ToOneHost_AreAtLeastOneSecondApart_WhileAnotherHostDoesNotWait()
    {
        var nadeo = new FakeNadeo(_ => FakeNadeo.Json(new { ok = true }));
        var client = nadeo.Client();

        await client.GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);
        var waitsBefore = nadeo.Waits.Count;
        await client.GetJsonAsync("NadeoLiveServices", LiveTop, CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(1), Assert.Single(nadeo.Waits.Skip(waitsBefore)));

        var download = await client.DownloadAsync(new Uri("https://core.trackmania.nadeo.live/mapRecords/x/replay"), CancellationToken.None);
        Assert.NotNull(download);
        Assert.Equal(waitsBefore + 1, nadeo.Waits.Count);
    }

    [Fact]
    public async Task DownloadAsync_ReturnsNull_ForAGhostBehindASecretThreshold()
    {
        var nadeo = new FakeNadeo(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        Assert.Null(await nadeo.Client().DownloadAsync(new Uri("https://core.trackmania.nadeo.live/mapRecords/x/replay"), CancellationToken.None));
    }
}
