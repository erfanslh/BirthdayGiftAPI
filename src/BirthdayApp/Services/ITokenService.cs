using BirthdayApp.Model;

namespace BirthdayApp.Services
{
    public interface ITokenService
    {
        // a signed JWT for the user, built from JwtOptions (issuer, audience, expiry)
        string CreateToken(ApplicationUser user);
    }
}
