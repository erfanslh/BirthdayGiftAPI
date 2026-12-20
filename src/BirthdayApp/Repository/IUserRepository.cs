using BirthdayApp.Model;

namespace BirthdayApp.Repository
{
    public interface IUserRepository
    {
        // Confirmed users (not the caller, nobody with a Blocked row to the caller) whose normalized email equals
        // normalizedEmail, or whose first, last or full name starts with query (ignoring case).
        // Sorted by first name, last name, id; skips `skip` rows and returns at most `take`.
        Task<IReadOnlyList<ApplicationUser>> SearchAsync(string callerId, string query, string normalizedEmail, int skip, int take);
    }
}
