namespace BirthdayApp.DTO
{
    /// <summary>
    /// One of my friends: always the other user of the friendship, never me.
    /// </summary>
    public class FriendDTO
    {
        public string Id { get; set; } = null!;
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        // Null until the friend completes their profile.
        public DateOnly? BirthDate { get; set; }
    }
}
