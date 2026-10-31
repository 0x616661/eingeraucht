using System.Net;
using System.Net.Http.Json;
using Eingeraucht.Api.Zones;
using Eingeraucht.Core.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eingeraucht.Tests;

public class TileTests
{
    [Fact]
    public void Tile_contains_its_coordinate()
    {
        var tile = Tile.At(14, 49.4141, 8.7104);
        var b = tile.Bounds;

        Assert.InRange(49.4141, b.South, b.North);
        Assert.InRange(8.7104, b.West, b.East);
    }

    [Fact]
    public void Covering_returns_all_tiles_of_a_box()
    {
        var box = new BoundingBox(49.40, 8.68, 49.42, 8.74);
        var tiles = Tile.Covering(14, box);

        Assert.All(tiles, t => Assert.True(t.Bounds.Intersects(box)));
        var union = BoundingBox.Union(tiles.Select(t => t.Bounds));
        Assert.True(union.South <= box.South && union.North >= box.North && union.West <= box.West && union.East >= box.East);
        Assert.InRange(tiles.Count, 4, 12);
    }
}

/// <summary>Fake Overpass: answers with a fixed status sequence per URL and counts calls.</summary>
public sealed class FakeOverpass : HttpMessageHandler
{
    public Dictionary<string, Queue<HttpStatusCode>> Statuses { get; } = new();
    public List<string> Calls { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var host = request.RequestUri!.Host;
        Calls.Add(host);
        var status = Statuses.TryGetValue(host, out var q) && q.Count > 0 ? q.Dequeue() : HttpStatusCode.OK;
        var response = new HttpResponseMessage(status);
        if (status == HttpStatusCode.OK)
        {
            response.Content = JsonContent.Create(new
            {
                elements = new object[]
                {
                    new { type = "node", id = 1, lat = 49.4141, lon = 8.7104, tags = new { amenity = "school", name = "dropped" } },
                    new { type = "way", id = 2, geometry = new[] { new { lat = 49.4142, lon = 8.7105 }, new { lat = 49.4143, lon = 8.7106 } },
                          tags = new { highway = "pedestrian" } },
                },
            });
        }
        return Task.FromResult(response);
    }
}

public sealed class ZoneApiFactory : ApiFactory
{
    public FakeOverpass Overpass { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // Location data is irrelevant here and its import would slow down every test.
        builder.UseSetting("Eingeraucht:GermanySeedPath", "none");
        builder.UseSetting("Eingeraucht:EuropeSeedPath", "none");
        builder.UseSetting("Eingeraucht:OverpassUrls:0", "https://first.test/api/interpreter");
        builder.UseSetting("Eingeraucht:OverpassUrls:1", "https://second.test/api/interpreter");
        builder.UseSetting("Eingeraucht:OverpassUrls:2", "https://third.test/api/interpreter");
        builder.ConfigureTestServices(s => s.AddHttpClient<OverpassClient>().ConfigurePrimaryHttpMessageHandler(() => Overpass));
    }
}

public class ZoneApiTests
{
    private const string Url = "/api/zones?south=49.413&west=8.709&north=49.415&east=8.712";

    private static async Task<HttpClient> LoginAsync(ApiFactory factory)
    {
        await factory.CreateUserAsync("zones", "geheim123");
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "zones", password = "geheim123" })).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Tiles_are_fetched_once_then_served_from_cache()
    {
        await using var factory = new ZoneApiFactory();
        var client = await LoginAsync(factory);

        var first = await client.GetFromJsonAsync<ZonesResponse>(Url);
        var second = await client.GetFromJsonAsync<ZonesResponse>(Url);

        Assert.Single(factory.Overpass.Calls);
        Assert.Equal(2, first!.Elements.Count);
        Assert.False(first.Incomplete);
        Assert.Equal(first.Elements.Select(e => e.Id), second!.Elements.Select(e => e.Id));
        Assert.Equal(["amenity"], first.Elements.Single(e => e.Id == 1).Tags!.Keys); // irrelevant tags stripped
    }

    [Fact]
    public async Task Falls_back_to_next_server_on_429_and_504()
    {
        await using var factory = new ZoneApiFactory();
        factory.Overpass.Statuses["first.test"] = new([HttpStatusCode.TooManyRequests]);
        factory.Overpass.Statuses["second.test"] = new([HttpStatusCode.GatewayTimeout]);
        var client = await LoginAsync(factory);

        var res = await client.GetFromJsonAsync<ZonesResponse>(Url);

        Assert.Equal(["first.test", "second.test", "third.test"], factory.Overpass.Calls);
        Assert.Equal(2, res!.Elements.Count);
    }

    [Fact]
    public async Task Reports_503_when_all_servers_fail_and_nothing_is_cached()
    {
        await using var factory = new ZoneApiFactory();
        foreach (var host in new[] { "first.test", "second.test", "third.test" })
            factory.Overpass.Statuses[host] = new([HttpStatusCode.TooManyRequests]);
        var client = await LoginAsync(factory);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(3, factory.Overpass.Calls.Count);

        // Failed servers are paused: the next request fails fast without hitting them again.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(3, factory.Overpass.Calls.Count);
    }

    [Fact]
    public async Task Serves_stale_cache_when_overpass_fails()
    {
        await using var factory = new ZoneApiFactory();
        var client = await LoginAsync(factory);
        await client.GetFromJsonAsync<ZonesResponse>(Url);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
            await db.ZoneTiles.ExecuteUpdateAsync(t => t.SetProperty(x => x.FetchedAt, DateTime.UtcNow.AddMonths(-7)));
        }
        foreach (var host in new[] { "first.test", "second.test", "third.test" })
            factory.Overpass.Statuses[host] = new([HttpStatusCode.TooManyRequests]);

        var res = await client.GetFromJsonAsync<ZonesResponse>(Url);

        Assert.Equal(2, res!.Elements.Count);
        Assert.Equal(4, factory.Overpass.Calls.Count); // initial fetch + one failed refresh round
    }

    [Theory]
    [InlineData(5, 1)]   // younger than half a year: served from cache
    [InlineData(7, 2)]   // older: refreshed from Overpass
    public async Task Cached_tiles_stay_valid_for_half_a_year(int ageMonths, int expectedOverpassCalls)
    {
        await using var factory = new ZoneApiFactory();
        var client = await LoginAsync(factory);
        await client.GetFromJsonAsync<ZonesResponse>(Url);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
            await db.ZoneTiles.ExecuteUpdateAsync(t => t.SetProperty(x => x.FetchedAt, DateTime.UtcNow.AddMonths(-ageMonths)));
        }
        await client.GetFromJsonAsync<ZonesResponse>(Url);

        Assert.Equal(expectedOverpassCalls, factory.Overpass.Calls.Count);
    }

    [Fact]
    public async Task Rejects_too_large_areas()
    {
        await using var factory = new ZoneApiFactory();
        var client = await LoginAsync(factory);
        var res = await client.GetAsync("/api/zones?south=48&west=8&north=50&east=10");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
