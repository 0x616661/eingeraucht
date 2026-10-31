using Eingeraucht.Core.Data;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.IO;
using Location = Eingeraucht.Core.Data.Location;

namespace Eingeraucht.Core.Locations;

/// <param name="DistanceKm">Distance to the place for nearest-place matches; null when the position lies inside the municipality.</param>
public sealed record LocatedPlace(int Id, string Key, string Name, string Bez, LocationKind Kind, string CountryCode, string Region, double? DistanceKm);

/// <summary>
/// In-memory lookup of the location for a coordinate: the German municipality containing it,
/// otherwise the nearest named place (European place or German municipality center).
/// </summary>
public sealed class LocationLocator
{
    /// <summary>Beyond this, a position counts as "nowhere" (e.g. at sea).</summary>
    public const double MaxNearestDistanceKm = 30;

    private const double EarthRadiusKm = 6371;
    private static readonly GeometryFactory Factory = new(new PrecisionModel(), 4326);

    private sealed record AreaEntry(LocatedPlace Place, IPreparedGeometry Area);
    private sealed record PointEntry(LocatedPlace Place, double Lat, double Lon, int? Population);

    private STRtree<AreaEntry> _areas = new();
    private STRtree<PointEntry> _points = new();

    /// <summary>Number of German cities ("Städte").</summary>
    public int CityCount { get; private set; }

    public int Count { get; private set; }

    public async Task ReloadAsync(EingerauchtDbContext db, CancellationToken ct = default) =>
        Load(await db.Locations.AsNoTracking().Where(l => l.Active).ToListAsync(ct));

    public void Load(IEnumerable<Location> locations)
    {
        var reader = new WKBReader();
        var areas = new STRtree<AreaEntry>();
        var points = new STRtree<PointEntry>();
        int count = 0, cities = 0;

        foreach (var l in locations)
        {
            var place = new LocatedPlace(l.Id, l.Key, l.Name, l.Bez, l.Kind, l.CountryCode, l.Region, null);
            if (l.Geometry is { Length: > 0 })
            {
                var geometry = reader.Read(l.Geometry);
                areas.Insert(geometry.EnvelopeInternal, new AreaEntry(place, PreparedGeometryFactory.Prepare(geometry)));
            }
            points.Insert(new Envelope(l.CenterLon, l.CenterLon, l.CenterLat, l.CenterLat), new PointEntry(place, l.CenterLat, l.CenterLon, l.Population));
            count++;
            if (l.Kind == LocationKind.City) cities++;
        }
        areas.Build();
        points.Build();

        (_areas, _points, Count, CityCount) = (areas, points, count, cities);
    }

    public LocatedPlace? Locate(double lat, double lon)
    {
        var point = Factory.CreatePoint(new Coordinate(lon, lat));
        foreach (var entry in _areas.Query(point.EnvelopeInternal))
        {
            if (entry.Area.Covers(point)) return entry.Place;
        }
        return Nearest(lat, lon);
    }

    /// <summary>
    /// Places are single points, so a large city's point can be farther away than a suburb's
    /// even inside the city. Distances are therefore scaled by a rough city radius derived
    /// from the population (at least 1.5 km; Paris ≈ 7 km).
    /// </summary>
    public static double ApproxRadiusKm(int? population) => Math.Max(1.5, 0.005 * Math.Sqrt(population ?? 0));

    private LocatedPlace? Nearest(double lat, double lon)
    {
        var dLat = MaxNearestDistanceKm / 111.32;
        var dLon = MaxNearestDistanceKm / (111.32 * Math.Max(Math.Cos(lat * Math.PI / 180), 0.01));
        var candidates = _points.Query(new Envelope(lon - dLon, lon + dLon, lat - dLat, lat + dLat))
            .Select(c => (Entry: c, Distance: HaversineKm(lat, lon, c.Lat, c.Lon)))
            .Where(c => c.Distance <= MaxNearestDistanceKm)
            .ToList();
        if (candidates.Count == 0) return null;

        var best = candidates.MinBy(c => c.Distance / ApproxRadiusKm(c.Entry.Population));
        return best.Entry.Place with { DistanceKm = Math.Round(best.Distance, 1) };
    }

    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double deg) => deg * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(a));
    }
}
