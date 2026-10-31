using Eingeraucht.Core.Data;
using Eingeraucht.Core.Locations;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Cli;

internal static class LocationCommands
{
    private const string RestartHint = "Hinweis: Eine laufende Web-App lädt die Orte erst nach einem Neustart neu.";

    public static async Task<int> ExportGermanyAsync(string gpkgPath, string outPath)
    {
        var seed = Vg250Reader.ReadSeed(gpkgPath, Console.WriteLine);
        await SeedFile.WriteAsync(outPath, seed);
        Console.WriteLine($"{seed.Municipalities.Count} Gemeinden nach '{outPath}' geschrieben ({new FileInfo(outPath).Length / 1024} KiB, Version {seed.Version}).");
        return 0;
    }

    public static async Task<int> ExportEuropeAsync(string citiesPath, string admin1Path, string outPath)
    {
        var seed = GeoNamesReader.ReadSeed(citiesPath, admin1Path, Console.WriteLine);
        await SeedFile.WriteAsync(outPath, seed);
        Console.WriteLine($"{seed.Places.Count} Orte nach '{outPath}' geschrieben ({new FileInfo(outPath).Length / 1024} KiB, Version {seed.Version}).");
        return 0;
    }

    public static async Task<int> ImportGermanyAsync(EingerauchtDbContext db, string path)
    {
        var seed = path.EndsWith(".gpkg", StringComparison.OrdinalIgnoreCase)
            ? Vg250Reader.ReadSeed(path, Console.WriteLine)
            : await SeedFile.ReadAsync<MunicipalitySeedFile>(path);

        Console.WriteLine($"Import {seed.Version}: {await LocationImporter.ImportAsync(db, seed)}");
        Console.WriteLine(RestartHint);
        return 0;
    }

    public static async Task<int> ImportEuropeAsync(EingerauchtDbContext db, string path)
    {
        var seed = await SeedFile.ReadAsync<PlaceSeedFile>(path);
        Console.WriteLine($"Import {seed.Version}: {await LocationImporter.ImportAsync(db, seed)}");
        Console.WriteLine(RestartHint);
        return 0;
    }

    public static async Task<int> StatsAsync(EingerauchtDbContext db)
    {
        var stats = await db.Locations.Where(l => l.Active)
            .GroupBy(l => new { l.Kind, l.CountryCode })
            .Select(g => new { g.Key.Kind, g.Key.CountryCode, Count = g.Count() })
            .OrderBy(g => g.Kind).ThenByDescending(g => g.Count)
            .ToListAsync();
        foreach (var s in stats) Console.WriteLine($"{s.Count,7}  {s.Kind,-12} {s.CountryCode}");
        Console.WriteLine($"{stats.Sum(s => s.Count),7}  gesamt");
        return 0;
    }
}
