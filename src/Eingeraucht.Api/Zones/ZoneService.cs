using System.IO.Compression;
using System.Text.Json;
using Eingeraucht.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Api.Zones;

/// <param name="Incomplete">Some tiles could not be loaded (Overpass unavailable and nothing cached).</param>
public record ZonesResponse(List<OsmElement> Elements, bool Incomplete);

/// <summary>
/// Serves OSM data for the prohibited-zone overlay from a shared tile cache. Missing tiles are fetched
/// from Overpass with one query per request, and only one Overpass query runs at a time server-wide,
/// so the public instances' rate limits are respected no matter how many users pan around.
/// </summary>
public sealed class ZoneService(IServiceScopeFactory scopes, OverpassClient overpass, EingerauchtOptions options, ILogger<ZoneService> logger)
{
    public const int TileZoom = 14;
    public const int MaxTilesPerRequest = 16;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _overpassGate = new(1, 1);

    public async Task<ZonesResponse> GetAsync(BoundingBox box, CancellationToken ct)
    {
        var tiles = Tile.Covering(TileZoom, box);
        if (tiles.Count > MaxTilesPerRequest)
            throw new ArgumentException("Kartenausschnitt zu groß für Verbotszonen.");

        var cached = await LoadAsync(tiles, ct);
        if (Stale(tiles, cached).Count > 0)
        {
            await _overpassGate.WaitAsync(ct);
            try
            {
                // Another request may have filled the cache while this one was waiting.
                cached = await LoadAsync(tiles, ct);
                var missing = Stale(tiles, cached);
                if (missing.Count > 0)
                {
                    // Not cancellable: if the browser gives up, the result still goes into the cache.
                    var fetched = await FetchAsync(missing, CancellationToken.None);
                    foreach (var (tile, tileElements) in fetched) cached[tile] = (DateTime.UtcNow, tileElements);
                }
            }
            catch (OverpassUnavailableException ex)
            {
                logger.LogWarning("{Message}", ex.Message);
                if (cached.Count == 0) throw;
            }
            finally
            {
                _overpassGate.Release();
            }
        }

        var elements = tiles.Where(cached.ContainsKey)
            .SelectMany(t => cached[t].Elements)
            .DistinctBy(e => (e.Type, e.Id))
            .ToList();
        return new ZonesResponse(elements, Incomplete: tiles.Any(t => !cached.ContainsKey(t)));
    }

    private List<Tile> Stale(List<Tile> tiles, Dictionary<Tile, (DateTime FetchedAt, List<OsmElement> Elements)> cached)
    {
        var freshAfter = DateTime.UtcNow.AddMonths(-options.ZoneCacheMonths);
        return tiles.Where(t => !cached.TryGetValue(t, out var c) || c.FetchedAt < freshAfter).ToList();
    }

    private async Task<Dictionary<Tile, List<OsmElement>>> FetchAsync(List<Tile> tiles, CancellationToken ct)
    {
        var elements = await overpass.QueryAsync(BoundingBox.Union(tiles.Select(t => t.Bounds)), ct);
        var perTile = tiles.ToDictionary(t => t, t => elements.Where(e => e.Bounds.Intersects(t.Bounds)).ToList());

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
        foreach (var (tile, tileElements) in perTile)
        {
            var row = await db.ZoneTiles.FindAsync([tile.Z, tile.X, tile.Y], ct);
            if (row is null) db.ZoneTiles.Add(row = new ZoneTile { Z = tile.Z, X = tile.X, Y = tile.Y, Data = [] });
            row.FetchedAt = DateTime.UtcNow;
            row.Data = Compress(tileElements);
        }
        await db.SaveChangesAsync(ct);
        return perTile;
    }

    private async Task<Dictionary<Tile, (DateTime FetchedAt, List<OsmElement> Elements)>> LoadAsync(List<Tile> tiles, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
        var xs = tiles.Select(t => t.X).Distinct().ToList();
        var ys = tiles.Select(t => t.Y).Distinct().ToList();
        var rows = await db.ZoneTiles.AsNoTracking()
            .Where(t => t.Z == TileZoom && xs.Contains(t.X) && ys.Contains(t.Y))
            .ToListAsync(ct);
        return rows.ToDictionary(r => new Tile(r.Z, r.X, r.Y), r => (r.FetchedAt, Decompress(r.Data)));
    }

    private static byte[] Compress(List<OsmElement> elements)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal))
            JsonSerializer.Serialize(gzip, elements, Json);
        return buffer.ToArray();
    }

    private static List<OsmElement> Decompress(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<List<OsmElement>>(gzip, Json) ?? [];
    }
}
