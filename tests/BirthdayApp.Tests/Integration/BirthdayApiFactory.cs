using System.Net.Http.Headers;
using System.Security.Cryptography;
using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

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

        // Uses the app's own TokenService, so test tokens are exactly what a real login returns.
        public string CreateToken(ApplicationUser user) =>
            Services.GetRequiredService<ITokenService>().CreateToken(user);
    }
}
