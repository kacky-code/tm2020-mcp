using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Tm2020Mcp.Nadeo;

/// <summary>A Nadeo service account (trackmania.com → service account). Never print the password.</summary>
public sealed record NadeoCredentials(string Login, string Password)
{
    public const string LoginVariable = "Nadeo__ServiceAccountLogin";
    public const string PasswordVariable = "Nadeo__ServiceAccountPassword";

    /// <summary>The credentials from the environment, the same variable names KackyGG uses, or null.</summary>
    public static NadeoCredentials? FromEnvironment() =>
        Environment.GetEnvironmentVariable(LoginVariable) is { Length: > 0 } login
        && Environment.GetEnvironmentVariable(PasswordVariable) is { Length: > 0 } password
            ? new NadeoCredentials(login, password)
            : null;

    public override string ToString() => $"NadeoCredentials {{ Login = {Login} }}";
}

/// <summary>
/// Calls Nadeo's game APIs with a service account. Keeps one token per audience until it expires,
/// sends at most one request per second to each host, and retries a 429 once after Retry-After.
/// Faster traffic gets accounts banned (vault <c>nadeo-api/wiki/Observed Behaviour.md</c>).
/// </summary>
public sealed class NadeoClient
{
    public const string CoreHost = "https://prod.trackmania.core.nadeo.online";
    public const string LiveHost = "https://live-services.trackmania.nadeo.live";
    public const string CoreAudience = "NadeoServices";
    public const string LiveAudience = "NadeoLiveServices";

    private static readonly TimeSpan Spacing = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http;
    private readonly NadeoCredentials _credentials;
    private readonly string _userAgent;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Dictionary<string, DateTimeOffset> _lastRequest = [];
    private readonly Dictionary<string, (string Token, DateTimeOffset Expires)> _tokens = [];

    /// <param name="userAgent">Nadeo asks every client to name the project and a contact.</param>
    public NadeoClient(
        HttpClient http,
        NadeoCredentials credentials,
        string userAgent,
        Func<DateTimeOffset>? now = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http;
        _credentials = credentials;
        _userAgent = userAgent;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _delay = delay ?? Task.Delay;
    }

    public async Task<JsonElement> GetJsonAsync(string audience, Uri url, CancellationToken ct)
    {
        var token = await TokenAsync(audience, ct);
        using var response = await SendAsync(() => Get(url, token), ct);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.Clone();
    }

    /// <summary>
    /// The file behind a record's <c>url</c>, or null when Nadeo refuses it: a record behind the map's
    /// secret threshold answers 403.
    /// </summary>
    public async Task<byte[]?> DownloadAsync(Uri url, CancellationToken ct)
    {
        var token = await TokenAsync(CoreAudience, ct);
        using var response = await SendAsync(() => Get(url, token), ct);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    private HttpRequestMessage Get(Uri url, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("nadeo_v1", $"t={token}");
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        return request;
    }

    private async Task<string> TokenAsync(string audience, CancellationToken ct)
    {
        if (_tokens.TryGetValue(audience, out var cached) && cached.Expires - ExpiryMargin > _now())
            return cached.Token;

        using var response = await SendAsync(() =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{CoreHost}/v2/authentication/token/basic")
            {
                Content = new StringContent(JsonSerializer.Serialize(new { audience }), Encoding.UTF8, "application/json"),
            };
            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_credentials.Login}:{_credentials.Password}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
            request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
            return request;
        }, ct);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Nadeo refused the service account login for {audience}: {(int)response.StatusCode}.");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var token = document.RootElement.GetProperty("accessToken").GetString()!;
        _tokens[audience] = (token, Expiry(token) ?? _now() + TimeSpan.FromMinutes(55));
        return token;
    }

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> build, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var request = build();
            await ThrottleAsync(request.RequestUri!.Host, ct);
            var response = await _http.SendAsync(request, ct);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
                return response;

            var wait = response.Headers.RetryAfter?.Delta
                ?? (response.Headers.RetryAfter?.Date is { } date ? date - _now() : DefaultRetryAfter);
            response.Dispose();
            if (attempt > 0)
                throw new HttpRequestException($"Nadeo answered 429 twice for {request.RequestUri!.Host}; stopping.");

            await _delay(wait > TimeSpan.Zero ? wait : DefaultRetryAfter, ct);
        }
    }

    private async Task ThrottleAsync(string host, CancellationToken ct)
    {
        if (_lastRequest.TryGetValue(host, out var last))
        {
            var wait = last + Spacing - _now();
            if (wait > TimeSpan.Zero)
                await _delay(wait, ct);
        }

        _lastRequest[host] = _now();
    }

    /// <summary>The <c>exp</c> claim of a JSON web token, or null when it cannot be read.</summary>
    private static DateTimeOffset? Expiry(string jwt)
    {
        try
        {
            var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var claims = JsonDocument.Parse(Convert.FromBase64String(payload));
            return DateTimeOffset.FromUnixTimeSeconds(claims.RootElement.GetProperty("exp").GetInt64());
        }
        catch (Exception ex) when (ex is FormatException or JsonException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }
}
