namespace BirthdayApp.DTO
{
    public class UpdateProfileDTO
    {
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public DateOnly BirthDate { get; set; }
    }
}
