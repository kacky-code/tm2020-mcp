using System.Net;
using System.Text;
using System.Text.Json;
using Tm2020Mcp.Nadeo;

namespace Tm2020Mcp.Tests.Nadeo;

/// <summary>
/// A scripted stand-in for Nadeo's three hosts, with a clock that only moves when the client waits.
/// Tests read <see cref="Requests"/> and <see cref="Waits"/> to see what the client did.
/// </summary>
internal sealed class FakeNadeo
{
    public const string Login = "svc-login";
    public const string Password = "svc-password";

    private readonly Func<HttpRequestMessage, HttpResponseMessage?> _routes;
    private int _tokens;

    public FakeNadeo(Func<HttpRequestMessage, HttpResponseMessage?> routes)
    {
        _routes = routes;
    }

    public DateTimeOffset Now { get; set; } = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromHours(1);

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<string> RequestBodies { get; } = [];

    public List<TimeSpan> Waits { get; } = [];

    public NadeoClient Client() =>
        new(
            new HttpClient(new Handler(this)),
            new NadeoCredentials(Login, Password),
            "tm2020-mcp / kacky.gg",
            () => Now,
            (wait, _) =>
            {
                Waits.Add(wait);
                Now += wait;
                return Task.CompletedTask;
            });

    public static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private HttpResponseMessage Token(string audience)
    {
        _tokens++;
        var payload = JsonSerializer.Serialize(new { aud = audience, n = _tokens, exp = (Now + TokenLifetime).ToUnixTimeSeconds() });
        var jwt = $"e30.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.sig";
        return Json(new { accessToken = jwt, refreshToken = "r" });
    }

    private sealed class Handler(FakeNadeo nadeo) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            nadeo.Requests.Add(request);
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            nadeo.RequestBodies.Add(body);

            if (request.RequestUri!.AbsolutePath == "/v2/authentication/token/basic")
                return nadeo.Token(JsonDocument.Parse(body).RootElement.GetProperty("audience").GetString()!);

            return nadeo._routes(request) ?? new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
