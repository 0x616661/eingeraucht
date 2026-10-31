using System.IO.Compression;
using System.Text.Json;

namespace Eingeraucht.Core.Locations;

/// <param name="Wkt">Boundary as WKT in WGS84; text compresses far better than base64 WKB.</param>
public sealed record MunicipalitySeedRecord(string Ags, string Name, string Bez, double Lat, double Lon, string Wkt);

/// <summary>All German municipalities (BKG VG250), pre-processed.</summary>
public sealed record MunicipalitySeedFile(string Version, string Source, List<MunicipalitySeedRecord> Municipalities);

/// <param name="Id">GeoNames id.</param>
/// <param name="Cc">ISO country code.</param>
/// <param name="Region">First-level administrative division.</param>
public sealed record PlaceSeedRecord(int Id, string Name, string Cc, string Region, double Lat, double Lon, int Population);

/// <summary>Populated places in Europe outside Germany (GeoNames), pre-processed.</summary>
public sealed record PlaceSeedFile(string Version, string Source, List<PlaceSeedRecord> Places);

/// <summary>Seeds are shipped as gzip-compressed JSON.</summary>
public static class SeedFile
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<T> ReadAsync<T>(string path, CancellationToken ct = default)
    {
        await using var file = File.OpenRead(path);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        return await JsonSerializer.DeserializeAsync<T>(gzip, Json, ct)
            ?? throw new InvalidDataException($"Seed '{path}' is empty.");
    }

    public static async Task WriteAsync<T>(string path, T seed, CancellationToken ct = default)
    {
        await using var file = File.Create(path);
        await using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        await JsonSerializer.SerializeAsync(gzip, seed, Json, ct);
    }
}
