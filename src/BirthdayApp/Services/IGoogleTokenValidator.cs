namespace BirthdayApp.Services
{
    public interface IGoogleTokenValidator
    {
        // returns who the token belongs to, or null when the token is not a valid Google ID token for this app
        Task<GoogleUser?> ValidateAsync(string idToken);
    }
}
