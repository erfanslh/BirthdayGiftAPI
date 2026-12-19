namespace BirthdayApp.Services
{
    /// <summary>What a valid Google ID token tells us about the person signing in.</summary>
    /// <param name="Subject">Google's permanent id for the account (never changes, unlike the email).</param>
    public sealed record GoogleUser(string Subject, string Email, bool EmailVerified, string? Name);
}
