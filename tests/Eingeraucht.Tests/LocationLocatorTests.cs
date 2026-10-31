using Eingeraucht.Core.Data;
using Eingeraucht.Core.Locations;
using NetTopologySuite.IO;

namespace Eingeraucht.Tests;

public class LocationLocatorTests
{
    private static readonly Lazy<LocationLocator> Locator = new(() =>
    {
        var germany = SeedFile.ReadAsync<MunicipalitySeedFile>(TestPaths.GermanySeed).GetAwaiter().GetResult();
        var europe = SeedFile.ReadAsync<PlaceSeedFile>(TestPaths.EuropeSeed).GetAwaiter().GetResult();
        var wkt = new WKTReader();
        var wkb = new WKBWriter();

        var locations = germany.Municipalities.Select(m => new Location
        {
            Key = "DE:" + m.Ags,
            Name = m.Name,
            Bez = m.Bez,
            Kind = LocationImporter.IsCity(m.Ags, m.Bez) ? LocationKind.City : LocationKind.Municipality,
            CountryCode = "DE",
            Region = States.FromAgs(m.Ags),
            CenterLat = m.Lat,
            CenterLon = m.Lon,
            Geometry = wkb.Write(wkt.Read(m.Wkt)),
        }).Concat(europe.Places.Select(p => new Location
        {
            Key = "GN:" + p.Id,
            Name = p.Name,
            Bez = "Ort",
            Kind = LocationKind.Place,
            CountryCode = p.Cc,
            Region = p.Region,
            CenterLat = p.Lat,
            CenterLon = p.Lon,
            Population = p.Population,
        })).Select((l, i) => { l.Id = i + 1; return l; });

        var locator = new LocationLocator();
        locator.Load(locations);
        return locator;
    });

    [Theory]
    [InlineData(50.9413, 6.9583, "Köln", "Nordrhein-Westfalen")]   // Kölner Dom
    [InlineData(52.5163, 13.3777, "Berlin", "Berlin")]            // Brandenburger Tor
    [InlineData(53.5503, 9.9930, "Hamburg", "Hamburg")]           // Rathaus
    [InlineData(48.1374, 11.5755, "München", "Bayern")]           // Marienplatz
    [InlineData(53.5396, 8.5809, "Bremerhaven", "Bremen")]
    public void Locates_german_cities(double lat, double lon, string expectedName, string expectedRegion)
    {
        var location = Locator.Value.Locate(lat, lon);

        Assert.NotNull(location);
        Assert.Equal(LocationKind.City, location.Kind);
        Assert.StartsWith(expectedName, location.Name);
        Assert.Equal(expectedRegion, location.Region);
        Assert.Null(location.DistanceKm);
    }

    [Fact]
    public void Villages_fall_back_to_their_municipality()
    {
        var location = Locator.Value.Locate(48.2662, 7.7225); // Rust (Baden), no town rights

        Assert.NotNull(location);
        Assert.Equal(LocationKind.Municipality, location.Kind);
        Assert.Equal("Rust", location.Name);
        Assert.Equal("Baden-Württemberg", location.Region);
    }

    [Theory]
    [InlineData(48.8584, 2.2945, "Paris", "FR")]          // Eiffelturm
    [InlineData(39.5696, 2.6502, "Palma", "ES")]          // Palma de Mallorca
    [InlineData(41.9028, 12.4964, "Rome", "IT")]
    [InlineData(47.0707, 15.4395, "Graz", "AT")]
    [InlineData(48.2082, 16.3738, "Vienna", "AT")]        // Stephansdom (Wiener Bezirke sind keine eigenen Orte)
    [InlineData(43.7230, 10.3966, "Pisa", "IT")]          // Schiefer Turm
    public void Locates_nearest_place_in_europe(double lat, double lon, string expectedName, string expectedCountry)
    {
        var location = Locator.Value.Locate(lat, lon);

        Assert.NotNull(location);
        Assert.Equal(LocationKind.Place, location.Kind);
        Assert.Contains(expectedName, location.Name);
        Assert.Equal(expectedCountry, location.CountryCode);
        Assert.InRange(location.DistanceKm!.Value, 0, 10);
    }

    [Theory]
    [InlineData(54.5, 6.0)]    // Nordsee
    [InlineData(40.0, -40.0)]  // Atlantik
    public void Returns_null_far_from_any_place(double lat, double lon) =>
        Assert.Null(Locator.Value.Locate(lat, lon));

    [Fact]
    public void Counts_german_cities() =>
        Assert.Equal(2057, Locator.Value.CityCount);
}
