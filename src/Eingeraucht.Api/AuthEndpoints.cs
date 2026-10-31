using System.Security.Claims;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Api;

public static class AuthEndpoints
{
    public const string LoginRateLimit = "login";
    private const string SecurityStampClaim = "eingeraucht:stamp";

    public record LoginRequest(string Username, string Password);
    public record MeResponse(string Username);

    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");

        auth.MapPost("/login", async (LoginRequest req, EingerauchtDbContext db, HttpContext http) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Username == (req.Username ?? "").Trim());
            if (!UserPasswords.Verify(user, req.Password ?? ""))
                return Results.Problem("Benutzername oder Passwort falsch.", statusCode: StatusCodes.Status401Unauthorized);

            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user!.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(SecurityStampClaim, user.SecurityStamp),
                ],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await http.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
            return Results.Ok(new MeResponse(user.Username));
        }).RequireRateLimiting(LoginRateLimit);

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        });

        auth.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new MeResponse(user.Identity!.Name!)))
            .RequireAuthorization();
    }

    public static int UserId(this ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Rejects cookies of deleted users or issued before the last password change.</summary>
    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext ctx)
    {
        var principal = ctx.Principal;
        if (principal is null || !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            ctx.RejectPrincipal();
            return;
        }

        var db = ctx.HttpContext.RequestServices.GetRequiredService<EingerauchtDbContext>();
        var stamp = await db.Users.Where(u => u.Id == userId).Select(u => u.SecurityStamp).SingleOrDefaultAsync();
        if (stamp is null || stamp != principal.FindFirstValue(SecurityStampClaim))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
