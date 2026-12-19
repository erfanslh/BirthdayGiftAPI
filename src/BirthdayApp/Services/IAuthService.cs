using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IAuthService
    {
        // creates the user and emails a code; throws ValidationFailedException with Identity's errors when it fails
        Task RegisterAsync(RegisterDTO registerDTO);
        // returns a JWT; throws UnauthorizedException (one message) for every failure, including an unconfirmed email
        Task<string> LoginAsync(LoginDTO loginDTO);
        // confirms the email with the account's password + the emailed code and returns a JWT; throws BadRequestException (one message) otherwise
        Task<string> VerifyEmailAsync(VerifyEmailDTO verifyDTO);
        // emails a new code to an unconfirmed user; does nothing (and says nothing) otherwise
        Task ResendCodeAsync(ResendCodeDTO resendDTO);
        // signs in with a Google ID token (finds, links or creates the user) and returns a JWT; throws UnauthorizedException (one message) otherwise
        Task<string> GoogleSignInAsync(GoogleSignInDTO googleDTO);
    }
}
