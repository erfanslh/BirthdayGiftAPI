using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IAuthService
    {
        // creates the user; throws ValidationFailedException with Identity's errors when it fails
        Task RegisterAsync(RegisterDTO registerDTO);
        // returns a JWT; throws UnauthorizedException for an unknown email or a wrong password
        Task<string> LoginAsync(LoginDTO loginDTO);
    }
}
