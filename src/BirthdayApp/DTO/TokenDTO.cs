namespace BirthdayApp.DTO
{
    /// <summary>The JWT returned by login, verify and Google sign-in.</summary>
    public class TokenDTO
    {
        public string Token { get; set; } = null!;
    }
}
