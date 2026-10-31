using Eingeraucht.Core.Data;
using Microsoft.AspNetCore.Identity;

namespace Eingeraucht.Core.Users;

public static class UserPasswords
{
    private static readonly PasswordHasher<User> Hasher = new();

    // Verified against when the username is unknown, so response timing does not reveal valid usernames.
    private static readonly string DummyHash = Hasher.HashPassword(null!, Guid.NewGuid().ToString());

    public static void SetPassword(User user, string password)
    {
        user.PasswordHash = Hasher.HashPassword(user, password);
        user.SecurityStamp = NewSecurityStamp();
    }

    public static bool Verify(User? user, string password)
    {
        if (user is null)
        {
            Hasher.VerifyHashedPassword(null!, DummyHash, password);
            return false;
        }
        return Hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
    }

    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");
}
