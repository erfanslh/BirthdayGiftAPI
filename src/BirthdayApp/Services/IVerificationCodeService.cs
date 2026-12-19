using BirthdayApp.Model;

namespace BirthdayApp.Services
{
    public interface IVerificationCodeService
    {
        // creates a new code (older codes stop working) and emails it; does nothing during the resend cooldown
        Task SendCodeAsync(ApplicationUser user);
        // tells the owner of a taken email that they already have an account
        Task SendAccountExistsAsync(ApplicationUser user);
        // true, once, for the user's newest code when it is unused, not expired and has tries left
        Task<bool> VerifyAsync(ApplicationUser user, string code);
    }
}
