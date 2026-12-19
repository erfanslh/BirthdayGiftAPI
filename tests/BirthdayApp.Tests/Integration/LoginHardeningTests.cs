using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// A failed login never reveals whether the email exists or the account is locked,
    /// and five wrong passwords lock the account.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class LoginHardeningTests : IAsyncLifetime
    {
        private const string Email = "user@example.test";
        private const string RightPassword = "Test!Pass123";
        private const string WrongPassword = "Wrong!Pass123";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public LoginHardeningTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            await _factory.CreateUserAsync(Email);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

        // The body without traceId, which differs for every request.
        private static async Task<string> FailureBodyAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.Remove("traceId");
            return body.ToJsonString();
        }

        [Fact]
        public async Task Unknown_email_and_wrong_password_get_the_same_response()
        {
            var unknown = await FailureBodyAsync(await LoginAsync("nobody@example.test", RightPassword));
            var wrong = await FailureBodyAsync(await LoginAsync(Email, WrongPassword));

            wrong.Should().Be(unknown);
        }

        [Fact]
        public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
        {
            for (var i = 0; i < 5; i++)
            {
                await LoginAsync(Email, WrongPassword);
            }

            var response = await LoginAsync(Email, RightPassword);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Locked_out_gets_the_same_response_as_unknown_email()
        {
            for (var i = 0; i < 5; i++)
            {
                await LoginAsync(Email, WrongPassword);
            }

            var locked = await FailureBodyAsync(await LoginAsync(Email, RightPassword));
            var unknown = await FailureBodyAsync(await LoginAsync("nobody@example.test", RightPassword));

            locked.Should().Be(unknown);
        }

        [Fact]
        public async Task Four_wrong_passwords_do_not_lock_the_account()
        {
            for (var i = 0; i < 4; i++)
            {
                await LoginAsync(Email, WrongPassword);
            }

            (await LoginAsync(Email, RightPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}
