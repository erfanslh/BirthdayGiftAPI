namespace BirthdayApp.DTO
{
    /// <summary>
    /// A friend whose next birthday is coming up.
    /// </summary>
    public class UpcomingBirthdayDTO
    {
        public string UserId { get; set; } = null!;
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public DateOnly BirthDate { get; set; }
        // The date it is celebrated this time (28 February for a 29 February birthday in a non-leap year).
        public DateOnly NextBirthday { get; set; }
        // 0 = today.
        public int DaysUntil { get; set; }
        public int TurningAge { get; set; }
    }
}
