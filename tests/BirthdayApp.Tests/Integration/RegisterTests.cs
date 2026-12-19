using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class RegisterTests : IAsyncLifetime
    {
        private const string ValidPassword = "Test!Pass123";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public RegisterTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private Task<HttpResponseMessage> RegisterAsync(string email, string password = ValidPassword, string birthDate = "1990-01-01") =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new
            {
                name = "New User",
                email,
                password,
                birthDate
            });

        private async Task<int> CountUsersAsync(string email)
        {
            await using var db = _database.CreateDbContext();
            return await db.Users.CountAsync(u => u.Email == email);
        }

        private static async Task<JsonElement> ShouldBeValidationProblemAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
            body.GetProperty("status").GetInt32().Should().Be(400);
            body.GetProperty("title").GetString().Should().Be("One or more validation errors occurred.");
            return body.GetProperty("errors");
        }

        [Fact]
        public async Task Valid_registration_creates_the_user()
        {
            var response = await RegisterAsync("new@example.test");

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await CountUsersAsync("new@example.test")).Should().Be(1);
        }

        [Fact]
        public async Task Duplicate_email_returns_400_with_identity_errors()
        {
            await _factory.CreateUserAsync("taken@example.test");

            var response = await RegisterAsync("taken@example.test");

            var errors = await ShouldBeValidationProblemAsync(response);
            errors.EnumerateObject().Select(e => e.Name).Should().Equal("Email");
            errors.GetProperty("Email").GetArrayLength().Should().Be(1);
            (await CountUsersAsync("taken@example.test")).Should().Be(1);
        }

        [Fact]
        public async Task Password_without_uppercase_and_symbol_returns_400()
        {
            var response = await RegisterAsync("weak@example.test", password: "password1");

            var errors = await ShouldBeValidationProblemAsync(response);
            errors.TryGetProperty("Password", out _).Should().BeTrue();
            (await CountUsersAsync("weak@example.test")).Should().Be(0);
        }

        [Fact]
        public async Task Birth_date_in_the_future_returns_400()
        {
            var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");

            var response = await RegisterAsync("future@example.test", birthDate: tomorrow);

            var errors = await ShouldBeValidationProblemAsync(response);
            errors.TryGetProperty("BirthDate", out _).Should().BeTrue();
            (await CountUsersAsync("future@example.test")).Should().Be(0);
        }
    }
}
