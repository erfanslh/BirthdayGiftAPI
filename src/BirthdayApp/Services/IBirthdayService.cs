using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IBirthdayService
    {
        // friends whose next birthday is within the next `days` days (today counts), soonest first
        Task<IReadOnlyList<UpcomingBirthdayDTO>> GetUpcomingAsync(string userId, int days);
    }
}
