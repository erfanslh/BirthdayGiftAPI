namespace BirthdayApp.DTO
{
    public class VerifyEmailDTO
    {
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
        public string Code { get; set; } = null!;
    }
}
