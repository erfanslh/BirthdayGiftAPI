using System.Net.Http.Headers;
using System.Security.Cryptography;
using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Runs the real API in memory against the test PostgreSQL container
    /// and can issue JWTs for test users. Emails go to <see cref="Emails"/> instead of an SMTP server.
    /// </summary>
    public sealed class BirthdayApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;
        private readonly string _jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

        private readonly bool _fakeEmail;
        private readonly int _authPermitLimit;
        private readonly int _authWindowSeconds;
        private readonly int _searchPermitLimit;

        // The rate limits are huge by default, so tests that call auth or search routes many times never hit them.
        public BirthdayApiFactory(PostgresFixture database, bool fakeEmail = true,
            int authPermitLimit = 1_000_000, int authWindowSeconds = 60, int searchPermitLimit = 1_000_000)
        {
            _connectionString = database.ConnectionString;
            _fakeEmail = fakeEmail;
            _authPermitLimit = authPermitLimit;
            _authWindowSeconds = authWindowSeconds;
            _searchPermitLimit = searchPermitLimit;
        }

        public FakeEmailSender Emails { get; } = new();

        // Google sign-in never calls Google in tests.
        public FakeGoogleTokenValidator Google { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
            builder.UseSetting("Jwt:Key", _jwtKey);
            builder.UseSetting("Jwt:Issuer", "BirthdayApp.Tests");
            builder.UseSetting("Jwt:Audience", "BirthdayApp.Tests");
            builder.UseSetting("RateLimit:PermitLimit", _authPermitLimit.ToString());
            builder.UseSetting("RateLimit:WindowSeconds", _authWindowSeconds.ToString());
            builder.UseSetting("RateLimit:SearchPermitLimit", _searchPermitLimit.ToString());
            builder.UseSetting("Google:ClientId", "birthdayapp-tests.apps.googleusercontent.com");
            builder.ConfigureTestServices(services => services.AddSingleton<IGoogleTokenValidator>(Google));
            if (_fakeEmail)
            {
                builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails));
            }
        }

        // A ready-to-use user: the email is already confirmed, so it can log in.
        public async Task<ApplicationUser> CreateUserAsync(string email, string name = "Test User")
        {
            using var scope = Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = name,
                BirthDate = new DateOnly(1990, 1, 1),
                EmailConfirmed = true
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
