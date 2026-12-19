using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BirthdayApp.Model;
using BirthdayApp.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BirthdayApp.Services
{
    /// <summary>
    /// The only place that creates JWTs. Registered as a singleton: it holds no per-request state,
    /// so the signing credentials are built once instead of on every login.
    /// </summary>
    public class TokenService : ITokenService
    {
        private static readonly JwtSecurityTokenHandler Handler = new();

        private readonly JwtOptions _options;
        private readonly SigningCredentials _credentials;

        public TokenService(IOptions<JwtOptions> options)
        {
            _options = options.Value;
            _credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)), SecurityAlgorithms.HmacSha256);
        }

        public string CreateToken(ApplicationUser user)
        {
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtRegisteredClaimNames.Email, user.Email!),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: _options.Issuer,
                audience: _options.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes),
                signingCredentials: _credentials);

            return Handler.WriteToken(token);
        }
    }
}
