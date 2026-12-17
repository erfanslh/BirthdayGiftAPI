using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BirthdayApp.Model;
using BirthdayApp.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Runs the real API in memory against the test PostgreSQL container
    /// and can issue JWTs for test users.
    /// </summary>
    public sealed class BirthdayApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;
        private readonly string _jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

        public BirthdayApiFactory(PostgresFixture database)
        {
            _connectionString = database.ConnectionString;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
            builder.UseSetting("Jwt:Key", _jwtKey);
            builder.UseSetting("Jwt:Issuer", "BirthdayApp.Tests");
            builder.UseSetting("Jwt:Audience", "BirthdayApp.Tests");
        }

        public async Task<ApplicationUser> CreateUserAsync(string email, string name = "Test User")
        {
            using var scope = Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Name = name,
                BirthDate = new DateOnly(1990, 1, 1)
            };

            var result = await userManager.CreateAsync(user, "Test!Pass123");
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Could not create test user '{email}': {errors}");
            }

            return user;
        }

        public HttpClient CreateClientFor(ApplicationUser user)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", CreateToken(user));
            return client;
        }

        public string CreateToken(ApplicationUser user)
        {
            var jwt = Services.GetRequiredService<IOptions<JwtOptions>>().Value;

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtRegisteredClaimNames.Email, user.Email!),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: jwt.Issuer,
                audience: jwt.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(jwt.ExpiryMinutes),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
