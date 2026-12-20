using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;
using BirthdayApp.Repository;

namespace BirthdayApp.Services
{
    /// <summary>
    /// Friends' upcoming birthdays. "Today" is the UTC date from the injected clock, so tests can fix it.
    /// </summary>
    public class BirthdayService : IBirthdayService
    {
        private readonly IFriendshipRepository _friendships;
        private readonly IMapper _mapper;
        private readonly TimeProvider _clock;

        public BirthdayService(IFriendshipRepository friendships, IMapper mapper, TimeProvider clock)
        {
            _friendships = friendships;
            _mapper = mapper;
            _clock = clock;
        }

        public async Task<IReadOnlyList<UpcomingBirthdayDTO>> GetUpcomingAsync(string userId, int days)
        {
            var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
            var friends = await _friendships.GetFriendsOfUserAsync(userId);

            // A friend list is small, so the date math runs here instead of in SQL.
            return friends
                .Where(f => f.BirthDate is not null)
                .Select(f => ToUpcoming(f, f.BirthDate!.Value, today))
                .Where(b => b.DaysUntil <= days)
                .OrderBy(b => b.DaysUntil)
                .ThenBy(b => b.FirstName)
                .ThenBy(b => b.LastName)
                .ThenBy(b => b.UserId)
                .ToList();
        }

        private UpcomingBirthdayDTO ToUpcoming(ApplicationUser friend, DateOnly birthDate, DateOnly today)
        {
            var next = BirthdayIn(today.Year, birthDate);
            if (next < today)
            {
                next = BirthdayIn(today.Year + 1, birthDate);
            }

            var result = _mapper.Map<UpcomingBirthdayDTO>(friend);
            result.NextBirthday = next;
            result.DaysUntil = next.DayNumber - today.DayNumber;
            result.TurningAge = next.Year - birthDate.Year;
            return result;
        }

        // A 29 February birthday is celebrated on 28 February when the year has no leap day.
        private static DateOnly BirthdayIn(int year, DateOnly birthDate) =>
            birthDate is { Month: 2, Day: 29 } && !DateTime.IsLeapYear(year)
                ? new DateOnly(year, 2, 28)
                : new DateOnly(year, birthDate.Month, birthDate.Day);
    }
}
