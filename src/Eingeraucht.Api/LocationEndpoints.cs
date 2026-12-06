using System.Security.Claims;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Locations;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Api;

public static class LocationEndpoints
{
    /// <param name="SmokedCount">How often the current user already has a pin of the requested activity at this location.</param>
    public record LocateResponse(LocatedPlace? Location, int SmokedCount);

    public static void MapLocationEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/locations/locate", async (double lat, double lon, LocationLocator locator, EingerauchtDbContext db, ClaimsPrincipal user,
            PinActivity activity = PinActivity.Smoke) =>
        {
            if (!Coordinates.AreValid(lat, lon)) return Results.Problem("Ungültige Koordinaten.", statusCode: StatusCodes.Status400BadRequest);

            var location = locator.Locate(lat, lon);
            var count = 0;
            if (location is not null)
            {
                var userId = user.UserId();
                count = await db.SmokedCities.Where(SmokedEndpoints.VisibleTo(userId)).CountAsync(s => s.LocationId == location.Id && s.Activity == activity);
            }
            return Results.Ok(new LocateResponse(location, count));
        }).RequireAuthorization();
    }
}

public static class Coordinates
{
    public static bool AreValid(double lat, double lon) =>
        double.IsFinite(lat) && double.IsFinite(lon) && lat is >= -90 and <= 90 && lon is >= -180 and <= 180;
}
