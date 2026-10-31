using Eingeraucht.Core.Locations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Core.Data;

public static class DatabaseInitializer
{
    public static DbContextOptions<EingerauchtDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<EingerauchtDbContext>().UseSqlite(connectionString).Options;

    /// <summary>Creates the database directory, applies migrations and enables WAL (so CLI and API can share the file).</summary>
    public static async Task MigrateAsync(EingerauchtDbContext db, CancellationToken ct = default)
    {
        var dataSource = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
        var dir = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        await db.Database.MigrateAsync(ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
    }

    /// <summary>Imports the German municipalities seed when it is newer than the last import.</summary>
    public static Task SeedGermanyIfNeededAsync(EingerauchtDbContext db, string seedPath, Action<string>? log = null, CancellationToken ct = default) =>
        SeedIfNeededAsync<MunicipalitySeedFile>(db, seedPath, LocationImporter.GermanyVersionKey, s => s.Version,
            seed => LocationImporter.ImportAsync(db, seed, ct), log, ct);

    /// <summary>Imports the European places seed when it is newer than the last import.</summary>
    public static Task SeedEuropeIfNeededAsync(EingerauchtDbContext db, string seedPath, Action<string>? log = null, CancellationToken ct = default) =>
        SeedIfNeededAsync<PlaceSeedFile>(db, seedPath, LocationImporter.EuropeVersionKey, s => s.Version,
            seed => LocationImporter.ImportAsync(db, seed, ct), log, ct);

    private static async Task SeedIfNeededAsync<T>(EingerauchtDbContext db, string seedPath, string versionKey, Func<T, string> version,
        Func<T, Task<ImportResult>> import, Action<string>? log, CancellationToken ct)
    {
        if (!File.Exists(seedPath))
        {
            log?.Invoke($"Seed '{seedPath}' not found, skipping.");
            return;
        }

        var seed = await SeedFile.ReadAsync<T>(seedPath, ct);
        var current = await db.Meta.FindAsync([versionKey], ct);
        if (current?.Value == version(seed)) return;

        var result = await import(seed);
        log?.Invoke($"Imported {Path.GetFileName(seedPath)} ({version(seed)}): {result}");
    }
}
