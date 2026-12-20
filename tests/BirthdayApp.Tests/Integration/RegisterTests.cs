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

        private Task<HttpResponseMessage> RegisterAsync(string email, string password = ValidPassword, string lastName = "User") =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new
            {
                firstName = "New",
                lastName,
                email,
                password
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
        public async Task Registration_saves_first_and_last_name_and_no_birth_date()
        {
            (await RegisterAsync("names@example.test")).StatusCode.Should().Be(HttpStatusCode.NoContent);

            await using var db = _database.CreateDbContext();
            var user = await db.Users.SingleAsync(u => u.Email == "names@example.test");
            user.FirstName.Should().Be("New");
            user.LastName.Should().Be("User");
            user.BirthDate.Should().BeNull();
        }

        [Fact]
        public async Task Missing_last_name_returns_400()
        {
            var response = await RegisterAsync("nolast@example.test", lastName: "");

            var errors = await ShouldBeValidationProblemAsync(response);
            errors.TryGetProperty("LastName", out _).Should().BeTrue();
            (await CountUsersAsync("nolast@example.test")).Should().Be(0);
        }
    }
}
