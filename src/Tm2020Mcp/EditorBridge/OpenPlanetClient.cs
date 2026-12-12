using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tm2020Mcp.EditorBridge;

public sealed class OpenPlanetClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private string _baseUrl;

    public OpenPlanetClient()
        : this(new HttpClient { Timeout = TimeSpan.FromSeconds(5) }, "http://127.0.0.1:29100")
    {
    }

    public OpenPlanetClient(HttpClient httpClient, string baseUrl)
    {
        _http = httpClient;
        _baseUrl = NormalizeBaseUrl(baseUrl);
    }

    public void SetBaseUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("Base URL cannot be empty.", nameof(url));

        _baseUrl = NormalizeBaseUrl(url);
    }

    public async Task<OpenPlanetStatus?> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _http.GetAsync($"{_baseUrl}/status", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<OpenPlanetStatusDto>(JsonOptions, cancellationToken) is { } dto
                ? dto.ToStatus()
                : null;
        }
        catch
        {
            return null;
        }
    }

    public async Task<OpenPlanetResult> AutosaveMapEditorAsync(CancellationToken cancellationToken = default)
    {
        return await PostAsync("/save", content: null, cancellationToken);
    }

    public async Task<OpenPlanetResult> CreateMapAsync(NewMapRequest request, CancellationToken cancellationToken = default)
    {
        using var content = JsonContent.Create(request, options: JsonOptions);
        return await PostAsync("/map/new", content, cancellationToken);
    }

    public async Task<OpenPlanetResult> PlaceMapBlocksAsync(IReadOnlyList<MapBlockPlacement> blocks, CancellationToken cancellationToken = default)
    {
        using var content = JsonContent.Create(new MapBlocksRequest(blocks), options: JsonOptions);
        return await PostAsync("/map/blocks", content, cancellationToken);
    }

    /// <param name="probe">
    /// Ask the bridge to read engine state off a block handle it has just deleted. That is a
    /// deliberate experiment, not a default: reading a freed handle is exactly the question
    /// being asked, and it could take the client down.
    /// </param>
    public async Task<OpenPlanetResult> RemoveMapBlocksAsync(
        IReadOnlyList<MapBlockRemoval> blocks,
        bool probe = false,
        CancellationToken cancellationToken = default)
    {
        using var content = JsonContent.Create(new RemoveBlocksRequest(blocks, probe), options: JsonOptions);
        return await PostAsync("/map/blocks/remove", content, cancellationToken);
    }

    public async Task<OpenPlanetResult> SaveMapAsAsync(string fileName, CancellationToken cancellationToken = default)
    {
        using var content = JsonContent.Create(new SaveMapRequest(fileName), options: JsonOptions);
        return await PostAsync("/map/save", content, cancellationToken);
    }

    private async Task<OpenPlanetResult> PostAsync(string path, HttpContent? content, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _http.PostAsync($"{_baseUrl}{path}", content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return new OpenPlanetResult(response.IsSuccessStatusCode, body);
        }
        catch (Exception ex)
        {
            return new OpenPlanetResult(false, ex.Message);
        }
    }

    private static string NormalizeBaseUrl(string url) => url.Trim().TrimEnd('/');

    private sealed record OpenPlanetStatusDto(
        [property: JsonPropertyName("running")] bool Running,
        [property: JsonPropertyName("editor_base")] bool EditorBase,
        [property: JsonPropertyName("map_editor")] bool MapEditor)
    {
        public OpenPlanetStatus ToStatus() => new(Running, EditorBase, MapEditor);
    }

    private sealed record MapBlocksRequest(
        [property: JsonPropertyName("blocks")] IReadOnlyList<MapBlockPlacement> Blocks);

    private sealed record RemoveBlocksRequest(
        [property: JsonPropertyName("blocks")] IReadOnlyList<MapBlockRemoval> Blocks,
        [property: JsonPropertyName("probe")] bool Probe);

    private sealed record SaveMapRequest(
        [property: JsonPropertyName("file_name")] string FileName);
}
