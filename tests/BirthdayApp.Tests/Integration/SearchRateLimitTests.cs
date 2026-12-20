using System.Net;
using System.Text.Json;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// User search has its own limit per signed-in user (it can tell whether an email is registered).
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class SearchRateLimitTests : IAsyncLifetime
    {
        private const int Limit = 3;

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public SearchRateLimitTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database, searchPermitLimit: Limit);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private static Task<HttpResponseMessage> SearchAsync(HttpClient client) => client.GetAsync("/api/users?query=bob");

        private async Task<HttpClient> SignedInAsync(string email) =>
            _factory.CreateClientFor(await _factory.CreateUserAsync(email));

        [Fact]
        public async Task Search_answers_429_problem_details_after_the_limit()
        {
            var client = await SignedInAsync("ann@example.test");
            for (var i = 0; i < Limit; i++)
            {
                (await SearchAsync(client)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            var response = await SearchAsync(client);

            response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter.Should().NotBeNull();
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            body.GetProperty("status").GetInt32().Should().Be(429);
        }

        [Fact]
        public async Task Each_user_has_their_own_limit()
        {
            var ann = await SignedInAsync("ann@example.test");
            var bob = await SignedInAsync("bob@example.test");
            for (var i = 0; i < Limit; i++)
            {
                await SearchAsync(ann);
            }

            (await SearchAsync(ann)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            (await SearchAsync(bob)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task The_search_limit_does_not_touch_other_routes()
        {
            var client = await SignedInAsync("ann@example.test");
            for (var i = 0; i <= Limit; i++)
            {
                await SearchAsync(client);
            }

            (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}
