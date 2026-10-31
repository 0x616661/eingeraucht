using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eingeraucht.Api.Zones;

public record OsmPoint(double Lat, double Lon);
public record OsmMember(string Type, string? Role, List<OsmPoint>? Geometry);

/// <summary>Slimmed-down Overpass element ("out geom"), passed through to the frontend.</summary>
public record OsmElement(string Type, long Id, double? Lat, double? Lon, List<OsmPoint>? Geometry, List<OsmMember>? Members,
    Dictionary<string, string>? Tags)
{
    [JsonIgnore]
    public BoundingBox Bounds
    {
        get
        {
            var points = Lat is { } lat && Lon is { } lon
                ? [new OsmPoint(lat, lon)]
                : (Geometry ?? []).Concat((Members ?? []).SelectMany(m => m.Geometry ?? [])).ToList();
            return points.Count == 0
                ? new BoundingBox(0, 0, 0, 0)
                : new BoundingBox(points.Min(p => p.Lat), points.Min(p => p.Lon), points.Max(p => p.Lat), points.Max(p => p.Lon));
        }
    }
}

public class OverpassUnavailableException(string message) : Exception(message);

/// <summary>Remembers failing Overpass instances so they get a break instead of more load (singleton).</summary>
public sealed class OverpassHealth(TimeProvider time)
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> _blockedUntil = new();

    public bool IsAvailable(string url) => !_blockedUntil.TryGetValue(url, out var until) || until <= time.GetUtcNow();
    public void Failed(string url) => _blockedUntil[url] = time.GetUtcNow() + Cooldown;
    public void Succeeded(string url) => _blockedUntil.TryRemove(url, out _);
}

/// <summary>Queries public Overpass instances in order until one answers.</summary>
public sealed class OverpassClient(HttpClient http, EingerauchtOptions options, OverpassHealth health, ILogger<OverpassClient> logger)
{
    /// <summary>Per instance; an overloaded server should not block the whole request for minutes.</summary>
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(25);

    private static readonly HashSet<string> KeptTags = ["amenity", "leisure", "highway", "area"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Response(List<OsmElement>? Elements, string? Remark);

    public async Task<List<OsmElement>> QueryAsync(BoundingBox box, CancellationToken ct)
    {
        var query = BuildQuery(box);
        foreach (var url in options.OverpassUrls.Where(health.IsAvailable))
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(ct);
            attempt.CancelAfter(AttemptTimeout);
            try
            {
                using var res = await http.PostAsync(url, new FormUrlEncodedContent([new("data", query)]), attempt.Token);
                if (!res.IsSuccessStatusCode)
                {
                    logger.LogWarning("Overpass {Url} answered {Status}, pausing it for {Cooldown}", url, (int)res.StatusCode, OverpassHealth.Cooldown);
                    health.Failed(url);
                    continue;
                }

                var body = await res.Content.ReadFromJsonAsync<Response>(Json, attempt.Token);
                // Overpass reports query timeouts as HTTP 200 with a "remark".
                if (body?.Elements is null || body.Remark?.Contains("error", StringComparison.OrdinalIgnoreCase) == true)
                {
                    logger.LogWarning("Overpass {Url} failed: {Remark}", url, body?.Remark);
                    health.Failed(url);
                    continue;
                }
                health.Succeeded(url);
                return body.Elements.Select(Slim).ToList();
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning("Overpass {Url} not reachable ({Error}), pausing it for {Cooldown}", url, ex.Message, OverpassHealth.Cooldown);
                health.Failed(url);
            }
        }
        throw new OverpassUnavailableException("Alle Overpass-Server sind gerade überlastet oder nicht erreichbar.");
    }

    private static OsmElement Slim(OsmElement e) =>
        e with { Tags = e.Tags?.Where(t => KeptTags.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value) };

    private static string BuildQuery(BoundingBox b)
    {
        var bbox = string.Create(CultureInfo.InvariantCulture, $"{b.South:F5},{b.West:F5},{b.North:F5},{b.East:F5}");
        return $"""
            [out:json][timeout:60][bbox:{bbox}];
            (
              nwr["amenity"~"^(school|kindergarten)$"];
              nwr["leisure"~"^(playground|pitch|sports_centre|sports_hall|stadium)$"];
              way["highway"="pedestrian"];
              relation["highway"="pedestrian"];
            );
            out geom qt;
            """;
    }
}
