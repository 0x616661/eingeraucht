using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Eingeraucht.Api;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eingeraucht.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"eingeraucht-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");
        builder.UseSetting("Eingeraucht:GermanySeedPath", TestPaths.GermanySeed);
        builder.UseSetting("Eingeraucht:EuropeSeedPath", TestPaths.EuropeSeed);
        builder.UseSetting("Eingeraucht:DataProtectionKeysPath", "");
        builder.UseSetting("Eingeraucht:LoginAttemptsPerMinute", "1000");
    }

    public async Task CreateUserAsync(string username, string password)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
        var user = new User { Username = username, PasswordHash = "", SecurityStamp = "", CreatedAt = DateTime.UtcNow };
        UserPasswords.SetPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    public async Task ChangePasswordAsync(string username, string password)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
        var user = await db.Users.SingleAsync(u => u.Username == username);
        UserPasswords.SetPassword(user, password);
        await db.SaveChangesAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Heidelberg, Alte Brücke
    private const double Lat = 49.4141, Lon = 8.7104;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private async Task<HttpClient> LoginAsync(string username)
    {
        await factory.CreateUserAsync(username, "geheim123");
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "geheim123" });
        res.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Api_requires_login()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/smoked")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        await factory.CreateUserAsync("wrongpw", "geheim123");
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "wrongpw", password = "falsch" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Smoking_a_city_roundtrip()
    {
        var client = await LoginAsync("roundtrip");

        var created = await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, note = "Brücke" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await created.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal("Heidelberg", item!.Name);

        var updated = await client.PutAsJsonAsync($"/api/smoked/{item.Id}", new { smokedOn = "2026-01-02", note = "Neue Notiz" });
        updated.EnsureSuccessStatusCode();

        var list = await client.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json);
        var only = Assert.Single(list!.Items);
        Assert.Equal(new DateOnly(2026, 1, 2), only.SmokedOn);
        Assert.Equal("Neue Notiz", only.Note);
        Assert.True(list.TotalCities > 2000);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/smoked/{item.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items);
    }

    [Fact]
    public async Task A_city_can_be_smoked_several_times()
    {
        var client = await LoginAsync("again");
        var locateUrl = FormattableString.Invariant($"/api/locations/locate?lat={Lat}&lon={Lon}");

        Assert.Equal(0, (await client.GetFromJsonAsync<LocationEndpoints.LocateResponse>(locateUrl, Json))!.SmokedCount);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, smokedOn = "2026-05-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/smoked", new { lat = 49.4100, lon = 8.6940, smokedOn = "2026-06-01" })).StatusCode);

        var located = await client.GetFromJsonAsync<LocationEndpoints.LocateResponse>(locateUrl, Json);
        Assert.Equal(2, located!.SmokedCount);

        var items = (await client.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items;
        Assert.Equal(2, items.Count);
        Assert.All(items, i => Assert.Equal("Heidelberg", i.Name));
        Assert.Single(items.Select(i => i.LocationId).Distinct());
    }

    [Fact]
    public async Task Beer_pins_are_separate_from_smoke_pins()
    {
        var client = await LoginAsync("prost");
        var buddy = await LoginAsync("kumpel");
        string LocateUrl(string? activity) =>
            FormattableString.Invariant($"/api/locations/locate?lat={Lat}&lon={Lon}") + (activity is null ? "" : $"&activity={activity}");

        var smoke = await (await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(PinActivity.Smoke, smoke!.Activity);

        var created = await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, activity = "Beer", note = "Pils" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var beer = await created.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal((PinActivity.Beer, "Heidelberg"), (beer!.Activity, beer.Name));

        // Each activity counts its own visits; without a parameter it is smoke.
        Assert.Equal(1, (await client.GetFromJsonAsync<LocationEndpoints.LocateResponse>(LocateUrl(null), Json))!.SmokedCount);
        Assert.Equal(1, (await client.GetFromJsonAsync<LocationEndpoints.LocateResponse>(LocateUrl("Beer"), Json))!.SmokedCount);

        // The list carries both, the client splits them; editing keeps the activity.
        var items = (await client.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items;
        Assert.Equal([PinActivity.Smoke, PinActivity.Beer], items.Select(i => i.Activity).Order());
        var edited = await (await client.PutAsJsonAsync($"/api/smoked/{beer.Id}", new { smokedOn = "2026-01-01" }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(PinActivity.Beer, edited!.Activity);

        var others = await buddy.GetFromJsonAsync<List<SmokedEndpoints.OtherPin>>("/api/smoked/others", Json);
        Assert.Equal(PinActivity.Beer, Assert.Single(others!, p => p.Id == beer.Id).Activity);
    }

    [Fact]
    public async Task Pin_is_placed_at_reported_position()
    {
        var client = await LoginAsync("position");

        var res = await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon });
        var item = await res.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);

        Assert.Equal(Lat, item!.Lat);
        Assert.Equal(Lon, item.Lon);
        Assert.Equal(PinSource.Gps, item.Source);
    }

    [Fact]
    public async Task Manual_pins_can_be_moved_gps_pins_cannot()
    {
        var client = await LoginAsync("manual");

        var gps = await (await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        var moveGps = await client.PutAsJsonAsync($"/api/smoked/{gps!.Id}", new { smokedOn = "2026-01-01", lat = 50.9413, lon = 6.9583 });
        Assert.Equal(HttpStatusCode.BadRequest, moveGps.StatusCode);

        // Manual entry in Köln, moved to München.
        var created = await client.PostAsJsonAsync("/api/smoked", new { lat = 50.9413, lon = 6.9583, source = "Manual" });
        var manual = await created.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(PinSource.Manual, manual!.Source);
        Assert.Equal("Köln", manual.Name);

        var moved = await client.PutAsJsonAsync($"/api/smoked/{manual.Id}", new { smokedOn = "2026-01-01", lat = 48.1374, lon = 11.5755 });
        var movedItem = await moved.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal("München", movedItem!.Name);
        Assert.Equal(48.1374, movedItem.Lat);

        // Moving into a city that already has a pin is fine; moving far away from any place is not.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/smoked/{manual.Id}", new { smokedOn = "2026-01-01", lat = Lat, lon = Lon })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PutAsJsonAsync($"/api/smoked/{manual.Id}", new { smokedOn = "2026-01-01", lat = 54.5, lon = 6.0 })).StatusCode);
    }

    [Fact]
    public async Task Village_falls_back_to_municipality_and_abroad_to_nearest_place()
    {
        var client = await LoginAsync("fallback");

        var village = await (await client.PostAsJsonAsync("/api/smoked", new { lat = 48.2662, lon = 7.7225 }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(("Rust", LocationKind.Municipality, "DE"), (village!.Name, village.Kind, village.CountryCode));

        var paris = await (await client.PostAsJsonAsync("/api/smoked", new { lat = 48.8584, lon = 2.2945, source = "Manual" }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(("Paris", LocationKind.Place, "FR"), (paris!.Name, paris.Kind, paris.CountryCode));
        Assert.Equal(48.8584, paris.Lat);
    }

    [Fact]
    public async Task Position_far_from_any_place_is_rejected()
    {
        var client = await LoginAsync("nowhere");
        var res = await client.PostAsJsonAsync("/api/smoked", new { lat = 54.5, lon = 6.0 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
    }

    [Fact]
    public async Task Users_cannot_see_or_modify_foreign_pins()
    {
        var alice = await LoginAsync("alice");
        var bob = await LoginAsync("bob");

        var created = await alice.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon });
        var item = await created.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);

        Assert.Empty((await bob.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/smoked/{item!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsJsonAsync($"/api/smoked/{item.Id}", new { smokedOn = "2026-01-01" })).StatusCode);

        // Bob can still smoke the same city himself.
        Assert.Equal(HttpStatusCode.Created, (await bob.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon })).StatusCode);
    }

    [Fact]
    public async Task Other_users_pins_are_visible_without_notes()
    {
        var carla = await LoginAsync("carla");
        var dave = await LoginAsync("dave");
        await carla.PostAsJsonAsync("/api/smoked", new { lat = 50.9413, lon = 6.9583, note = "geheim" });
        await dave.PostAsJsonAsync("/api/smoked", new { lat = 48.1374, lon = 11.5755 });

        var json = await dave.GetStringAsync("/api/smoked/others");
        var others = JsonSerializer.Deserialize<List<SmokedEndpoints.OtherPin>>(json, Json)!;

        var carlasPin = Assert.Single(others, p => p.Username == "carla");
        Assert.Equal("Köln", carlasPin.Name);
        Assert.DoesNotContain(others, p => p.Username == "dave");
        Assert.DoesNotContain("geheim", json);
    }

    private static async Task<int> UserIdAsync(HttpClient client, string username) =>
        (await client.GetFromJsonAsync<List<SmokedEndpoints.UserRef>>("/api/users", Json))!.Single(u => u.Username == username).Id;

    [Fact]
    public async Task Owner_adds_participant_who_sees_the_pin_and_can_leave()
    {
        var tim = await LoginAsync("tim");
        var julian = await LoginAsync("julian");
        var julianId = await UserIdAsync(tim, "julian");

        var created = await tim.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, note = "zu zweit", participantIds = new[] { julianId } });
        var pin = await created.Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(["julian"], pin!.Participants.Select(p => p.Username));
        Assert.True(pin.IsOwner);

        // Julian sees it as his pin too (with note), but only as participant; it counts for his locate.
        var shared = Assert.Single((await julian.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items);
        Assert.False(shared.IsOwner);
        Assert.Equal("tim", shared.Owner.Username);
        Assert.Equal("zu zweit", shared.Note);
        var locate = await julian.GetFromJsonAsync<LocationEndpoints.LocateResponse>(FormattableString.Invariant($"/api/locations/locate?lat={Lat}&lon={Lon}"), Json);
        Assert.Equal(1, locate!.SmokedCount);
        Assert.DoesNotContain(await julian.GetFromJsonAsync<List<SmokedEndpoints.OtherPin>>("/api/smoked/others", Json) ?? [], p => p.Id == pin.Id);

        // He can neither edit nor delete it ...
        Assert.Equal(HttpStatusCode.NotFound, (await julian.PutAsJsonAsync($"/api/smoked/{pin.Id}", new { smokedOn = "2026-01-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await julian.DeleteAsync($"/api/smoked/{pin.Id}")).StatusCode);

        // ... but he can leave it.
        Assert.Equal(HttpStatusCode.NoContent, (await julian.DeleteAsync($"/api/smoked/{pin.Id}/participation")).StatusCode);
        Assert.Empty((await julian.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items);
        var timsPin = Assert.Single((await tim.GetFromJsonAsync<SmokedEndpoints.SmokedListResponse>("/api/smoked", Json))!.Items);
        Assert.Empty(timsPin.Participants);
        Assert.Equal(HttpStatusCode.NotFound, (await julian.DeleteAsync($"/api/smoked/{pin.Id}/participation")).StatusCode);
    }

    [Fact]
    public async Task Owner_manages_participants_via_update()
    {
        var owner = await LoginAsync("owner");
        await LoginAsync("guest1");
        await LoginAsync("guest2");
        var (g1, g2) = (await UserIdAsync(owner, "guest1"), await UserIdAsync(owner, "guest2"));

        var pin = await (await owner.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, participantIds = new[] { g1 } }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);

        var swapped = await (await owner.PutAsJsonAsync($"/api/smoked/{pin!.Id}", new { smokedOn = "2026-01-01", participantIds = new[] { g2 } }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(["guest2"], swapped!.Participants.Select(p => p.Username));

        // Omitting participantIds keeps them.
        var kept = await (await owner.PutAsJsonAsync($"/api/smoked/{pin.Id}", new { smokedOn = "2026-01-02" }))
            .Content.ReadFromJsonAsync<SmokedEndpoints.SmokedItem>(Json);
        Assert.Equal(["guest2"], kept!.Participants.Select(p => p.Username));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync($"/api/smoked/{pin.Id}", new { smokedOn = "2026-01-01", participantIds = new[] { 999999 } })).StatusCode);
    }

    [Fact]
    public async Task Password_change_invalidates_sessions()
    {
        var client = await LoginAsync("stamp");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        await factory.ChangePasswordAsync("stamp", "anderes123");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Rejects_invalid_input()
    {
        var client = await LoginAsync("invalid");
        var future = DateOnly.FromDateTime(DateTime.Now).AddDays(5).ToString("yyyy-MM-dd");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, smokedOn = future })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/smoked", new { lat = Lat, lon = Lon, note = new string('x', 501) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/locations/locate?lat=200&lon=0")).StatusCode);
    }
}
