namespace Eingeraucht.Api.Zones;

public static class ZoneEndpoints
{
    public static void MapZoneEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/zones", async (double south, double west, double north, double east, ZoneService zones, CancellationToken ct) =>
        {
            if (!Coordinates.AreValid(south, west) || !Coordinates.AreValid(north, east) || south > north || west > east)
                return Results.Problem("Ungültiger Kartenausschnitt.", statusCode: StatusCodes.Status400BadRequest);

            try
            {
                return Results.Ok(await zones.GetAsync(new BoundingBox(south, west, north, east), ct));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (OverpassUnavailableException ex)
            {
                return Results.Problem($"{ex.Message} Bitte später erneut versuchen.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }).RequireAuthorization();
    }
}
