using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    /// <summary>
    /// Checking a password (or a code) against its hash is slow on purpose. When a request is refused before
    /// any real check, verifying against this dummy hash makes it take the same time, so timing reveals nothing.
    /// </summary>
    public static class DummyPasswordHash
    {
        private static readonly ApplicationUser User = new();
        // A real hash of a random value, made once with Identity's default hasher (same cost as real hashes).
        private static readonly string Hash =
            new PasswordHasher<ApplicationUser>().HashPassword(User, Guid.NewGuid().ToString());

        public static void Verify(IPasswordHasher<ApplicationUser> hasher, string value)
        {
            hasher.VerifyHashedPassword(User, Hash, value);
        }
    }
}
