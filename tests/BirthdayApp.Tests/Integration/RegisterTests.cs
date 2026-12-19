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
        public async Task Taken_email_gets_the_same_answer_as_a_new_one()
        {
            await _factory.CreateUserAsync("taken@example.test");

            var taken = await RegisterAsync("taken@example.test");
            var fresh = await RegisterAsync("fresh@example.test");

            taken.StatusCode.Should().Be(fresh.StatusCode);
            (await taken.Content.ReadAsStringAsync()).Should().Be(await fresh.Content.ReadAsStringAsync());
            (await CountUsersAsync("taken@example.test")).Should().Be(1);
        }

        [Fact]
        public async Task Registering_a_taken_email_does_not_change_the_existing_account()
        {
            await _factory.CreateUserAsync("taken@example.test");

            await RegisterAsync("taken@example.test", password: "Other!Pass456");

            var client = _factory.CreateClient();
            (await client.PostAsJsonAsync("/api/auth/login", new { email = "taken@example.test", password = ValidPassword }))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            (await client.PostAsJsonAsync("/api/auth/login", new { email = "taken@example.test", password = "Other!Pass456" }))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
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
