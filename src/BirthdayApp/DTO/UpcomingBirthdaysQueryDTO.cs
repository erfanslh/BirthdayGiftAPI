namespace BirthdayApp.DTO
{
    /// <summary>Query string of GET /api/friends/birthdays: ?days=30.</summary>
    public class UpcomingBirthdaysQueryDTO
    {
        // Birthdays from today up to and including today + Days.
        public int Days { get; set; } = 30;
    }
}
