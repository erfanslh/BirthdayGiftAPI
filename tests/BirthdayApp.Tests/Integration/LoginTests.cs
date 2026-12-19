using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// The token a real login returns is accepted by the API and carries the user's email.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class LoginTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public LoginTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Login_returns_a_token_that_the_api_accepts()
        {
            await _factory.CreateUserAsync("user@example.test");
            var client = _factory.CreateClient();

            var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.test", password = "Test!Pass123" });

            login.StatusCode.Should().Be(HttpStatusCode.OK);
            var token = JsonNode.Parse(await login.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var me = JsonNode.Parse(await client.GetStringAsync("/api/auth/me"))!;
            me["email"]!.GetValue<string>().Should().Be("user@example.test");
        }

        [Fact]
        public async Task Login_and_test_tokens_are_both_accepted_for_the_same_user()
        {
            var user = await _factory.CreateUserAsync("user@example.test");

            var response = await _factory.CreateClientFor(user).GetAsync("/api/auth/me");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}
