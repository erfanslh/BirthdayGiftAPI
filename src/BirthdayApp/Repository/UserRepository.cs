using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Repository
{
    public class UserRepository : IUserRepository
    {
        // Escape character for LIKE patterns, so a typed % or _ is a plain character, not a wildcard.
        private const string LikeEscape = "\\";

        private readonly ApplicationDbContext _context;

        public UserRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<ApplicationUser>> SearchAsync(string callerId, string query, string normalizedEmail, int skip, int take)
        {
            var startsWith = EscapeLike(query) + "%";

            return await _context.Users.AsNoTracking()
                .Where(u => u.Id != callerId && u.EmailConfirmed)
                .Where(u => u.NormalizedEmail == normalizedEmail
                    || EF.Functions.ILike(u.FirstName, startsWith, LikeEscape)
                    || EF.Functions.ILike(u.LastName, startsWith, LikeEscape)
                    || EF.Functions.ILike(u.FirstName + " " + u.LastName, startsWith, LikeEscape))
                .Where(u => !_context.Friendships.Any(f => f.Status == FriendshipStatus.Blocked &&
                    ((f.RequesterId == callerId && f.ReceiverId == u.Id) ||
                     (f.ReceiverId == callerId && f.RequesterId == u.Id))))
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .ThenBy(u => u.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync();
        }

        // The escape character first, so the escapes added after it are not escaped again.
        private static string EscapeLike(string value) =>
            value.Replace(LikeEscape, LikeEscape + LikeEscape)
                 .Replace("%", LikeEscape + "%")
                 .Replace("_", LikeEscape + "_");
    }
}
