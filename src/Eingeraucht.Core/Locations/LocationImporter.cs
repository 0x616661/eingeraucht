using Eingeraucht.Core.Data;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.IO;

namespace Eingeraucht.Core.Locations;

public sealed record ImportResult(int Added, int Updated, int Removed, int Deactivated)
{
    public override string ToString() =>
        $"{Added} added, {Updated} updated, {Removed} removed, {Deactivated} deactivated (still referenced by pins)";
}

public static class LocationImporter
{
    public const string GermanyVersionKey = "SeedVersion:DE";
    public const string EuropeVersionKey = "SeedVersion:Europe";
    public const string GermanyKeyPrefix = "DE:";
    public const string EuropeKeyPrefix = "GN:";

    // City states whose BEZ might not contain "Stadt" but which are cities.
    private static readonly HashSet<string> AlwaysCities = ["11000000" /* Berlin */, "02000000" /* Hamburg */];

    /// <summary>"Definition Stadt": municipalities whose official designation contains "Stadt".</summary>
    public static bool IsCity(string ags, string bez) =>
        bez.Contains("stadt", StringComparison.OrdinalIgnoreCase) || AlwaysCities.Contains(ags);

    public static Task<ImportResult> ImportAsync(EingerauchtDbContext db, MunicipalitySeedFile seed, CancellationToken ct = default) =>
        ImportAsync(db, GermanyKeyPrefix, GermanyVersionKey, seed.Version, seed.Municipalities.Select(m => new Location
        {
            Key = GermanyKeyPrefix + m.Ags,
            Name = m.Name,
            Bez = m.Bez,
            Kind = IsCity(m.Ags, m.Bez) ? LocationKind.City : LocationKind.Municipality,
            CountryCode = "DE",
            Region = States.FromAgs(m.Ags),
            CenterLat = m.Lat,
            CenterLon = m.Lon,
            Geometry = WkbFromWkt(m.Wkt),
        }), ct);

    public static Task<ImportResult> ImportAsync(EingerauchtDbContext db, PlaceSeedFile seed, CancellationToken ct = default) =>
        ImportAsync(db, EuropeKeyPrefix, EuropeVersionKey, seed.Version, seed.Places.Select(p => new Location
        {
            Key = EuropeKeyPrefix + p.Id,
            Name = p.Name,
            Bez = "Ort",
            Kind = LocationKind.Place,
            CountryCode = p.Cc,
            Region = p.Region,
            CenterLat = p.Lat,
            CenterLon = p.Lon,
            Population = p.Population,
        }), ct);

    private static byte[] WkbFromWkt(string wkt) => new WKBWriter().Write(new WKTReader().Read(wkt));

    /// <summary>Upserts by key. Locations of this source missing from the seed are deleted, or deactivated if pins reference them.</summary>
    private static async Task<ImportResult> ImportAsync(EingerauchtDbContext db, string keyPrefix, string versionKey, string version,
        IEnumerable<Location> incoming, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            var existing = await db.Locations.Where(l => l.Key.StartsWith(keyPrefix)).ToDictionaryAsync(l => l.Key, ct);
            int added = 0, updated = 0, removed = 0, deactivated = 0;

            foreach (var loc in incoming)
            {
                if (!existing.Remove(loc.Key, out var current))
                {
                    db.Locations.Add(loc);
                    added++;
                    continue;
                }

                current.Name = loc.Name;
                current.Bez = loc.Bez;
                current.Kind = loc.Kind;
                current.CountryCode = loc.CountryCode;
                current.Region = loc.Region;
                current.CenterLat = loc.CenterLat;
                current.CenterLon = loc.CenterLon;
                current.Geometry = loc.Geometry;
                current.Population = loc.Population;
                current.Active = true;
                updated++;
            }

            var referenced = (await db.SmokedCities.Select(s => s.LocationId).Distinct().ToListAsync(ct)).ToHashSet();
            foreach (var obsolete in existing.Values)
            {
                if (referenced.Contains(obsolete.Id))
                {
                    obsolete.Active = false;
                    deactivated++;
                }
                else
                {
                    db.Locations.Remove(obsolete);
                    removed++;
                }
            }

            var meta = await db.Meta.FindAsync([versionKey], ct);
            if (meta is null) db.Meta.Add(new AppMeta { Key = versionKey, Value = version });
            else meta.Value = version;

            db.ChangeTracker.DetectChanges();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new ImportResult(added, updated, removed, deactivated);
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = true;
            db.ChangeTracker.Clear();
        }
    }
}
