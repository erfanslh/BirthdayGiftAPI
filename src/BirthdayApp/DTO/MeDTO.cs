namespace BirthdayApp.DTO
{
    public class MeDTO
    {
        public string Id { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public DateOnly? BirthDate { get; set; }
        // False until both names and the birthday are set: the frontend then shows "complete your profile".
        public bool ProfileComplete { get; set; }
    }
}
