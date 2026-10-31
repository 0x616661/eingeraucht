using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Eingeraucht.Api;
using Eingeraucht.Api.Zones;
using Eingeraucht.Core.Locations;
using Eingeraucht.Core.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var options = builder.Configuration.GetSection(EingerauchtOptions.Section).Get<EingerauchtOptions>() ?? new();

// Relative paths are resolved against the content root, independent of the process working directory.
string ResolvePath(string path) => Path.GetFullPath(path, builder.Environment.ContentRootPath);
options.GermanySeedPath = ResolvePath(options.GermanySeedPath);
options.EuropeSeedPath = ResolvePath(options.EuropeSeedPath);
if (options.OverpassUrls.Length == 0) options.OverpassUrls = EingerauchtOptions.DefaultOverpassUrls;
if (!string.IsNullOrEmpty(options.DataProtectionKeysPath)) options.DataProtectionKeysPath = ResolvePath(options.DataProtectionKeysPath);

var connection = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("Default") ?? "Data Source=data/eingeraucht.db");
if (connection.DataSource != ":memory:") connection.DataSource = ResolvePath(connection.DataSource);
builder.Services.AddDbContext<EingerauchtDbContext>(o => o.UseSqlite(connection.ToString()));
builder.Services.AddSingleton<LocationLocator>();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<ZoneService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<OverpassHealth>();
builder.Services.AddHttpClient<OverpassClient>(http =>
{
    // Overpass asks clients to identify themselves.
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Eingeraucht/1.0 (self-hosted cannabis zone map)");
    http.Timeout = OverpassClient.AttemptTimeout + TimeSpan.FromSeconds(5);
});
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Eingeraucht");
if (!string.IsNullOrEmpty(options.DataProtectionKeysPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(options.DataProtectionKeysPath));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "eingeraucht.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = options.CookieSecure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
        o.Events.OnValidatePrincipal = AuthEndpoints.ValidatePrincipalAsync;
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthEndpoints.LoginRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = options.LoginAttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EingerauchtDbContext>();
    await DatabaseInitializer.MigrateAsync(db);
    void Log(string msg) => app.Logger.LogInformation("{Message}", msg);
    await DatabaseInitializer.SeedGermanyIfNeededAsync(db, options.GermanySeedPath, Log);
    await DatabaseInitializer.SeedEuropeIfNeededAsync(db, options.EuropeSeedPath, Log);
    var locator = app.Services.GetRequiredService<LocationLocator>();
    await locator.ReloadAsync(db);
    app.Logger.LogInformation("{Count} locations loaded ({Cities} German cities)", locator.Count, locator.CityCount);
}

// Vite puts content-hashed files into /assets, which can be cached forever. Everything else
// (index.html, manifest, icons) is revalidated so an app installed on the home screen picks up updates.
var contentTypes = new FileExtensionContentTypeProvider();
contentTypes.Mappings[".webmanifest"] = "application/manifest+json";
var staticFiles = new StaticFileOptions
{
    ContentTypeProvider = contentTypes,
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl =
        ctx.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
};

app.UseDefaultFiles();
app.UseStaticFiles(staticFiles);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/healthz", () => Results.Ok("ok"));
var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapLocationEndpoints();
api.MapSmokedEndpoints();
api.MapZoneEndpoints();
api.MapFallback(() => Results.NotFound());

app.MapFallbackToFile("index.html", staticFiles);

app.Run();

public partial class Program;
