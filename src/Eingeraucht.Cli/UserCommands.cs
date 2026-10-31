using System.Text.RegularExpressions;
using Eingeraucht.Core.Data;
using Eingeraucht.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Cli;

internal static partial class UserCommands
{
    private const int MinPasswordLength = 8;

    [GeneratedRegex(@"^[A-Za-z0-9._-]{2,64}$")]
    private static partial Regex ValidUsername();

    public static async Task<int> AddAsync(EingerauchtDbContext db, string username)
    {
        if (!ValidUsername().IsMatch(username))
        {
            Console.Error.WriteLine("Ungültiger Nutzername (2–64 Zeichen: Buchstaben, Ziffern, . _ -).");
            return 1;
        }
        if (await db.Users.AnyAsync(u => u.Username == username))
        {
            Console.Error.WriteLine($"Nutzer '{username}' existiert bereits.");
            return 1;
        }
        if (ReadNewPassword() is not { } password) return 1;

        var user = new User { Username = username, PasswordHash = "", SecurityStamp = "", CreatedAt = DateTime.UtcNow };
        UserPasswords.SetPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        Console.WriteLine($"Nutzer '{username}' angelegt.");
        return 0;
    }

    public static async Task<int> ChangePasswordAsync(EingerauchtDbContext db, string username)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Username == username);
        if (user is null) return NotFound(username);
        if (ReadNewPassword() is not { } password) return 1;

        UserPasswords.SetPassword(user, password);
        await db.SaveChangesAsync();
        Console.WriteLine($"Passwort für '{user.Username}' geändert, bestehende Sitzungen sind abgemeldet.");
        return 0;
    }

    public static async Task<int> ListAsync(EingerauchtDbContext db)
    {
        var users = await db.Users.OrderBy(u => u.Username)
            .Select(u => new { u.Username, u.CreatedAt, Pins = u.SmokedCities.Count })
            .ToListAsync();
        if (users.Count == 0)
        {
            Console.WriteLine("Keine Nutzer vorhanden.");
            return 0;
        }
        Console.WriteLine($"{"Nutzer",-24} {"Angelegt",-16}   Pins");
        foreach (var u in users)
            Console.WriteLine($"{u.Username,-24} {u.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm} {u.Pins,6}");
        return 0;
    }

    public static async Task<int> DeleteAsync(EingerauchtDbContext db, string username, bool skipConfirm)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Username == username);
        if (user is null) return NotFound(username);
        if (!skipConfirm && !ConsoleInput.Confirm($"Nutzer '{user.Username}' und alle eingerauchten Städte löschen?"))
        {
            Console.WriteLine("Abgebrochen.");
            return 1;
        }

        db.Users.Remove(user);
        await db.SaveChangesAsync();
        Console.WriteLine($"Nutzer '{user.Username}' gelöscht.");
        return 0;
    }

    private static string? ReadNewPassword()
    {
        var password = ConsoleInput.ReadSecret("Passwort: ");
        if (password.Length < MinPasswordLength)
        {
            Console.Error.WriteLine($"Das Passwort muss mindestens {MinPasswordLength} Zeichen lang sein.");
            return null;
        }
        if (!Console.IsInputRedirected && ConsoleInput.ReadSecret("Passwort wiederholen: ") != password)
        {
            Console.Error.WriteLine("Die Passwörter stimmen nicht überein.");
            return null;
        }
        return password;
    }

    private static int NotFound(string username)
    {
        Console.Error.WriteLine($"Nutzer '{username}' nicht gefunden.");
        return 1;
    }
}
