using System.Security.Claims;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Locations;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Api;

public static class SmokedEndpoints
{
    public record SmokedItem(int Id, int LocationId, string Name, string Bez, LocationKind Kind, string CountryCode, string Region,
        double Lat, double Lon, PinSource Source, DateOnly SmokedOn, string? Note, DateTime CreatedAt);

    /// <param name="TotalCities">Number of German cities, for the "X of N cities" progress.</param>
    public record SmokedListResponse(int TotalCities, List<SmokedItem> Items);
    public record CreateRequest(double Lat, double Lon, DateOnly? SmokedOn, string? Note, PinSource Source = PinSource.Gps);

    /// <param name="Lat">New position; only allowed for manually entered pins.</param>
    public record UpdateRequest(DateOnly SmokedOn, string? Note, double? Lat = null, double? Lon = null);

    /// <summary>Another user's pin. Notes stay private and are deliberately not included.</summary>
    public record OtherPin(int Id, string Username, string Name, string Bez, LocationKind Kind, string CountryCode, string Region,
        double Lat, double Lon, DateOnly SmokedOn);

    public static void MapSmokedEndpoints(this RouteGroupBuilder api)
    {
        var smoked = api.MapGroup("/smoked").RequireAuthorization();

        smoked.MapGet("/", async (EingerauchtDbContext db, LocationLocator locator, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var items = await Project(db.SmokedCities.Where(s => s.UserId == userId)
                    .OrderByDescending(s => s.SmokedOn).ThenByDescending(s => s.Id))
                .ToListAsync();
            return Results.Ok(new SmokedListResponse(locator.CityCount, items));
        });

        smoked.MapGet("/others", async (EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var pins = await db.SmokedCities.Where(s => s.UserId != userId)
                .OrderBy(s => s.SmokedOn)
                .Select(s => new OtherPin(s.Id, s.User.Username, s.Location.Name, s.Location.Bez, s.Location.Kind,
                    s.Location.CountryCode, s.Location.Region, s.Lat, s.Lon, s.SmokedOn))
                .ToListAsync();
            return Results.Ok(pins);
        });

        smoked.MapPost("/", async (CreateRequest req, EingerauchtDbContext db, LocationLocator locator, ClaimsPrincipal user) =>
        {
            if (Validate(req.SmokedOn, req.Note) is { } problem) return problem;

            var userId = user.UserId();
            var (location, locationProblem) = ResolveLocation(locator, req.Lat, req.Lon);
            if (locationProblem is not null) return locationProblem;

            var entity = new SmokedCity
            {
                UserId = userId,
                LocationId = location!.Id,
                Lat = req.Lat,
                Lon = req.Lon,
                Source = req.Source,
                SmokedOn = req.SmokedOn ?? DateOnly.FromDateTime(DateTime.Now),
                Note = Normalize(req.Note),
                CreatedAt = DateTime.UtcNow,
            };
            db.SmokedCities.Add(entity);
            await db.SaveChangesAsync();

            var item = await Project(db.SmokedCities.Where(s => s.Id == entity.Id)).SingleAsync();
            return Results.Created($"/api/smoked/{entity.Id}", item);
        });

        smoked.MapPut("/{id:int}", async (int id, UpdateRequest req, EingerauchtDbContext db, LocationLocator locator, ClaimsPrincipal user) =>
        {
            if (Validate(req.SmokedOn, req.Note) is { } problem) return problem;

            var userId = user.UserId();
            var entity = await db.SmokedCities.SingleOrDefaultAsync(s => s.Id == id && s.UserId == userId);
            if (entity is null) return Results.NotFound();

            if (req.Lat is { } lat && req.Lon is { } lon && (lat != entity.Lat || lon != entity.Lon))
            {
                if (entity.Source != PinSource.Manual)
                    return Results.Problem("Die Position von GPS-Einträgen kann nicht geändert werden.", statusCode: StatusCodes.Status400BadRequest);

                var (location, locationProblem) = ResolveLocation(locator, lat, lon);
                if (locationProblem is not null) return locationProblem;
                entity.LocationId = location!.Id;
                entity.Lat = lat;
                entity.Lon = lon;
            }

            entity.SmokedOn = req.SmokedOn;
            entity.Note = Normalize(req.Note);
            await db.SaveChangesAsync();
            return Results.Ok(await Project(db.SmokedCities.Where(s => s.Id == id)).SingleAsync());
        });

        smoked.MapDelete("/{id:int}", async (int id, EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var deleted = await db.SmokedCities.Where(s => s.Id == id && s.UserId == userId).ExecuteDeleteAsync();
            return deleted == 0 ? Results.NotFound() : Results.NoContent();
        });
    }

    /// <summary>The location is always resolved on the server from the submitted position.</summary>
    /// <remarks>A location may be smoked any number of times; every visit is its own pin.</remarks>
    private static (LocatedPlace? Location, IResult? Problem) ResolveLocation(LocationLocator locator, double lat, double lon)
    {
        if (!Coordinates.AreValid(lat, lon))
            return (null, Results.Problem("Ungültige Koordinaten.", statusCode: StatusCodes.Status400BadRequest));

        var location = locator.Locate(lat, lon);
        if (location is null)
            return (null, Results.Problem($"Kein Ort im Umkreis von {LocationLocator.MaxNearestDistanceKm:0} km gefunden.", statusCode: StatusCodes.Status422UnprocessableEntity));

        return (location, null);
    }

    private static IQueryable<SmokedItem> Project(IQueryable<SmokedCity> query) =>
        query.Select(s => new SmokedItem(s.Id, s.LocationId, s.Location.Name, s.Location.Bez, s.Location.Kind, s.Location.CountryCode,
            s.Location.Region, s.Lat, s.Lon, s.Source, s.SmokedOn, s.Note, s.CreatedAt));

    private static IResult? Validate(DateOnly? smokedOn, string? note)
    {
        // One day of slack for clients in a time zone ahead of the server.
        if (smokedOn > DateOnly.FromDateTime(DateTime.Now).AddDays(1))
            return Results.Problem("Das Datum liegt in der Zukunft.", statusCode: StatusCodes.Status400BadRequest);
        if (note?.Length > EingerauchtDbContext.NoteMaxLength)
            return Results.Problem($"Die Notiz darf höchstens {EingerauchtDbContext.NoteMaxLength} Zeichen lang sein.", statusCode: StatusCodes.Status400BadRequest);
        return null;
    }

    private static string? Normalize(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
