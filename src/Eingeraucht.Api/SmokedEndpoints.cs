using System.Security.Claims;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Locations;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Api;

/// <summary>Pins of both activities (smoke and beer); the client splits them into separate maps and lists.</summary>
public static class SmokedEndpoints
{
    public record UserRef(int Id, string Username);

    /// <param name="IsOwner">False when the current user was only added as a participant.</param>
    public record SmokedItem(int Id, int LocationId, string Name, string Bez, LocationKind Kind, string CountryCode, string Region,
        double Lat, double Lon, PinSource Source, PinActivity Activity, DateOnly SmokedOn, string? Note, DateTime CreatedAt,
        UserRef Owner, bool IsOwner, List<UserRef> Participants);

    /// <param name="TotalCities">Number of German cities, for the "X of N cities" progress.</param>
    public record SmokedListResponse(int TotalCities, List<SmokedItem> Items);

    public record CreateRequest(double Lat, double Lon, DateOnly? SmokedOn, string? Note, PinSource Source = PinSource.Gps,
        List<int>? ParticipantIds = null, PinActivity Activity = PinActivity.Smoke);

    /// <param name="Lat">New position; only allowed for manually entered pins.</param>
    /// <param name="ParticipantIds">New participant list; unchanged when null.</param>
    public record UpdateRequest(DateOnly SmokedOn, string? Note, double? Lat = null, double? Lon = null, List<int>? ParticipantIds = null);

    /// <summary>Another user's pin. Notes stay private and are deliberately not included.</summary>
    public record OtherPin(int Id, string Username, string Name, string Bez, LocationKind Kind, string CountryCode, string Region,
        double Lat, double Lon, PinActivity Activity, DateOnly SmokedOn, List<string> Participants);

    public static void MapSmokedEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/users", async (EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            return Results.Ok(await db.Users.Where(u => u.Id != userId).OrderBy(u => u.Username)
                .Select(u => new UserRef(u.Id, u.Username)).ToListAsync());
        }).RequireAuthorization();

        var smoked = api.MapGroup("/smoked").RequireAuthorization();

        smoked.MapGet("/", async (EingerauchtDbContext db, LocationLocator locator, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var items = await Project(db.SmokedCities.Where(VisibleTo(userId))
                    .OrderByDescending(s => s.SmokedOn).ThenByDescending(s => s.Id), userId)
                .ToListAsync();
            return Results.Ok(new SmokedListResponse(locator.CityCount, items));
        });

        smoked.MapGet("/others", async (EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            // Pins the user takes part in are already in their own list.
            var pins = await db.SmokedCities
                .Where(s => s.UserId != userId && !s.Participants.Any(p => p.UserId == userId))
                .OrderBy(s => s.SmokedOn)
                .Select(s => new OtherPin(s.Id, s.User.Username, s.Location.Name, s.Location.Bez, s.Location.Kind,
                    s.Location.CountryCode, s.Location.Region, s.Lat, s.Lon, s.Activity, s.SmokedOn,
                    s.Participants.OrderBy(p => p.User.Username).Select(p => p.User.Username).ToList()))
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
                Activity = req.Activity,
                SmokedOn = req.SmokedOn ?? DateOnly.FromDateTime(DateTime.Now),
                Note = Normalize(req.Note),
                CreatedAt = DateTime.UtcNow,
            };
            if (await SetParticipantsAsync(db, entity, req.ParticipantIds ?? [], userId) is { } participantProblem) return participantProblem;

            db.SmokedCities.Add(entity);
            await db.SaveChangesAsync();

            var item = await Project(db.SmokedCities.Where(s => s.Id == entity.Id), userId).SingleAsync();
            return Results.Created($"/api/smoked/{entity.Id}", item);
        });

        smoked.MapPut("/{id:int}", async (int id, UpdateRequest req, EingerauchtDbContext db, LocationLocator locator, ClaimsPrincipal user) =>
        {
            if (Validate(req.SmokedOn, req.Note) is { } problem) return problem;

            // Only the owner may edit; participants can only leave.
            var userId = user.UserId();
            var entity = await db.SmokedCities.Include(s => s.Participants).SingleOrDefaultAsync(s => s.Id == id && s.UserId == userId);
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

            if (req.ParticipantIds is not null && await SetParticipantsAsync(db, entity, req.ParticipantIds, userId) is { } participantProblem)
                return participantProblem;

            entity.SmokedOn = req.SmokedOn;
            entity.Note = Normalize(req.Note);
            await db.SaveChangesAsync();
            return Results.Ok(await Project(db.SmokedCities.Where(s => s.Id == id), userId).SingleAsync());
        });

        smoked.MapDelete("/{id:int}", async (int id, EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var deleted = await db.SmokedCities.Where(s => s.Id == id && s.UserId == userId).ExecuteDeleteAsync();
            return deleted == 0 ? Results.NotFound() : Results.NoContent();
        });

        // A participant removes themselves from someone else's pin.
        smoked.MapDelete("/{id:int}/participation", async (int id, EingerauchtDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.UserId();
            var removed = await db.PinParticipants.Where(p => p.SmokedCityId == id && p.UserId == userId).ExecuteDeleteAsync();
            return removed == 0 ? Results.NotFound() : Results.NoContent();
        });
    }

    /// <summary>Pins the user owns or was added to.</summary>
    public static System.Linq.Expressions.Expression<Func<SmokedCity, bool>> VisibleTo(int userId) =>
        s => s.UserId == userId || s.Participants.Any(p => p.UserId == userId);

    /// <summary>Replaces the participant list. The owner is never a participant of their own pin.</summary>
    private static async Task<IResult?> SetParticipantsAsync(EingerauchtDbContext db, SmokedCity entity, List<int> ids, int ownerId)
    {
        var wanted = ids.Where(i => i != ownerId).ToHashSet();
        var existing = await db.Users.Where(u => wanted.Contains(u.Id)).Select(u => u.Id).ToListAsync();
        if (existing.Count != wanted.Count)
            return Results.Problem("Unbekannter Nutzer als Teilnehmer.", statusCode: StatusCodes.Status400BadRequest);

        entity.Participants.RemoveAll(p => !wanted.Contains(p.UserId));
        foreach (var id in wanted.Where(id => entity.Participants.All(p => p.UserId != id)))
            entity.Participants.Add(new PinParticipant { UserId = id, AddedAt = DateTime.UtcNow });
        return null;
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

    private static IQueryable<SmokedItem> Project(IQueryable<SmokedCity> query, int userId) =>
        query.Select(s => new SmokedItem(s.Id, s.LocationId, s.Location.Name, s.Location.Bez, s.Location.Kind, s.Location.CountryCode,
            s.Location.Region, s.Lat, s.Lon, s.Source, s.Activity, s.SmokedOn, s.Note, s.CreatedAt,
            new UserRef(s.UserId, s.User.Username),
            s.UserId == userId,
            s.Participants.OrderBy(p => p.User.Username).Select(p => new UserRef(p.UserId, p.User.Username)).ToList()));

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
