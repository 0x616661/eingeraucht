using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Eingeraucht.Core.Locations;

namespace Eingeraucht.Cli;

/// <summary>
/// Reads populated places in Europe (outside Germany, which is covered by VG250) from a GeoNames
/// cities dump (e.g. cities500.zip) plus admin1CodesASCII.txt for region names.
/// </summary>
internal static partial class GeoNamesReader
{
    private static readonly HashSet<string> EuropeanCountries =
    [
        "AD", "AL", "AT", "AX", "BA", "BE", "BG", "BY", "CH", "CY", "CZ", "DK", "EE", "ES", "FI", "FO", "FR", "GB", "GG", "GI",
        "GR", "HR", "HU", "IE", "IM", "IS", "IT", "JE", "LI", "LT", "LU", "LV", "MC", "MD", "ME", "MK", "MT", "NL", "NO", "PL",
        "PT", "RO", "RS", "RU", "SE", "SI", "SJ", "SK", "SM", "TR", "UA", "VA", "XK",
    ];

    // Sections of places (city districts), historical, abandoned and destroyed places are not useful as pin locations.
    private static readonly HashSet<string> ExcludedFeatureCodes = ["PPLX", "PPLH", "PPLQ", "PPLW", "PPLCH"];

    // Rough European bounding box; cuts off Asian Russia. Turkey and Cyprus stay in (popular holiday destinations).
    private const double MinLat = 27, MaxLat = 72, MinLon = -32, MaxLon = 60;

    public static PlaceSeedFile ReadSeed(string citiesPath, string admin1Path, Action<string> log)
    {
        var regions = File.ReadLines(admin1Path)
            .Select(l => l.Split('\t'))
            .Where(f => f.Length >= 2)
            .ToDictionary(f => f[0], f => f[1]);

        var places = new List<PlaceSeedRecord>();
        var perCountry = new SortedDictionary<string, int>();
        foreach (var line in ReadLines(citiesPath))
        {
            // Columns: id, name, asciiname, alternatenames, lat, lon, feature class, feature code, country, cc2, admin1, ..., population (14)
            var f = line.Split('\t');
            if (f.Length < 15 || f[6] != "P" || ExcludedFeatureCodes.Contains(f[7]) || !EuropeanCountries.Contains(f[8])) continue;

            var lat = double.Parse(f[4], CultureInfo.InvariantCulture);
            var lon = double.Parse(f[5], CultureInfo.InvariantCulture);
            if (lat is < MinLat or > MaxLat || lon is < MinLon or > MaxLon) continue;

            places.Add(new PlaceSeedRecord(
                int.Parse(f[0], CultureInfo.InvariantCulture),
                f[1],
                f[8],
                regions.GetValueOrDefault($"{f[8]}.{f[10]}", ""),
                Math.Round(lat, 5),
                Math.Round(lon, 5),
                int.TryParse(f[14], CultureInfo.InvariantCulture, out var population) ? population : 0));
        }

        places = RemoveNumberedDistricts(places, log);
        foreach (var p in places) perCountry[p.Cc] = perCountry.GetValueOrDefault(p.Cc) + 1;

        log(string.Join(" ", perCountry.Select(c => $"{c.Key}:{c.Value}")));
        log($"{places.Count} Orte gelesen.");

        var version = "geonames-" + File.GetLastWriteTimeUtc(citiesPath).ToString("yyyy-MM-dd");
        return new PlaceSeedFile(version, "GeoNames (geonames.org), CC BY 4.0", places);
    }

    /// <summary>
    /// GeoNames codes some districts as regular places, e.g. "Paris 16 Passy" or "Marseille 01".
    /// Drop "{name} {number}…" entries when a place called "{name}" exists in the same country.
    /// </summary>
    private static List<PlaceSeedRecord> RemoveNumberedDistricts(List<PlaceSeedRecord> places, Action<string> log)
    {
        var names = places.Select(p => (p.Cc, p.Name)).ToHashSet();
        var kept = places.Where(p =>
        {
            var m = NumberedDistrict().Match(p.Name);
            return !m.Success || !names.Contains((p.Cc, m.Groups[1].Value));
        }).ToList();
        log($"{places.Count - kept.Count} nummerierte Stadtbezirke entfernt.");
        return kept;
    }

    [GeneratedRegex(@"^(.+?) \d{1,2}(?: .*)?$")]
    private static partial Regex NumberedDistrict();

    private static IEnumerable<string> ReadLines(string path)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var line in File.ReadLines(path)) yield return line;
            yield break;
        }

        using var zip = ZipFile.OpenRead(path);
        var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"Keine .txt-Datei in '{path}'.");
        using var reader = new StreamReader(entry.Open());
        while (reader.ReadLine() is { } line) yield return line;
    }
}
