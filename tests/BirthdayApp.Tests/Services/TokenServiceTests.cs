using Microsoft.IdentityModel.JsonWebTokens;
using System.Text;
using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Options;
using BirthdayApp.Services;
using Microsoft.IdentityModel.Tokens;

namespace BirthdayApp.Tests.Services
{
    public class TokenServiceTests
    {
        private static readonly JwtOptions Options = new()
        {
            Key = new string('k', 32),
            Issuer = "BirthdayAPI",
            Audience = "BirthdayAppUsers",
            ExpiryMinutes = 60
        };

        private static readonly ApplicationUser User = new() { Id = "user-1", Email = "user@example.test" };

        private readonly TokenService _service = new(Microsoft.Extensions.Options.Options.Create(Options));

        // Read with JsonWebTokenHandler (the handler JwtBearer validates with), not the older JwtSecurityTokenHandler.
        private JsonWebToken CreateAndRead() => new JsonWebTokenHandler().ReadJsonWebToken(_service.CreateToken(User));

        [Fact]
        public void Token_carries_the_user_id_email_and_a_token_id()
        {
            var token = CreateAndRead();

            token.Subject.Should().Be("user-1");
            token.GetClaim(JwtRegisteredClaimNames.Email).Value.Should().Be("user@example.test");
            token.Id.Should().NotBeNullOrWhiteSpace();
        }

        [Fact]
        public void Token_uses_the_configured_issuer_audience_and_expiry()
        {
            var token = CreateAndRead();

            token.Issuer.Should().Be("BirthdayAPI");
            token.Audiences.Should().Equal("BirthdayAppUsers");
            token.ValidTo.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(60), TimeSpan.FromMinutes(1));
        }

        [Fact]
        public async Task Token_is_signed_with_the_configured_key()
        {
            var parameters = new TokenValidationParameters
            {
                ValidIssuer = Options.Issuer,
                ValidAudience = Options.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Options.Key))
            };

            var result = await new JsonWebTokenHandler().ValidateTokenAsync(_service.CreateToken(User), parameters);

            result.IsValid.Should().BeTrue(result.Exception?.Message);
        }

        [Fact]
        public void Each_token_gets_a_new_token_id()
        {
            CreateAndRead().Id.Should().NotBe(CreateAndRead().Id);
        }
    }
}
