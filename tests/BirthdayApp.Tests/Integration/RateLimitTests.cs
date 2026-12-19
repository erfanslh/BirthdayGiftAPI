using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// The public auth routes share one limit per client: past it they answer 429 ProblemDetails.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class RateLimitTests : IAsyncLifetime
    {
        private const int Limit = 3;

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public RateLimitTests(PostgresFixture database)
        {
            _database = database;
            // A long window, so app startup on the first request can't end the window mid-test.
            _factory = new BirthdayApiFactory(database, authPermitLimit: Limit, authWindowSeconds: 60);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private Task<HttpResponseMessage> PostAsync(HttpClient client, string route) =>
            client.PostAsJsonAsync(route, new { email = "nobody@example.test", password = "Test!Pass123" });

        [Theory]
        [InlineData("/api/auth/register")]
        [InlineData("/api/auth/login")]
        [InlineData("/api/auth/verify")]
        [InlineData("/api/auth/resend")]
        [InlineData("/api/auth/google")]
        public async Task Each_auth_route_answers_429_after_the_limit(string route)
        {
            var client = _factory.CreateClient();
            for (var i = 0; i < Limit; i++)
            {
                (await PostAsync(client, route)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
            }

            (await PostAsync(client, route)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }

        [Fact]
        public async Task The_auth_routes_share_one_limit()
        {
            var client = _factory.CreateClient();
            await PostAsync(client, "/api/auth/login");
            await PostAsync(client, "/api/auth/register");
            await PostAsync(client, "/api/auth/resend");

            (await PostAsync(client, "/api/auth/verify")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }

        [Fact]
        public async Task A_rejected_request_gets_problem_details_and_retry_after()
        {
            var client = _factory.CreateClient();
            for (var i = 0; i < Limit; i++)
            {
                await PostAsync(client, "/api/auth/login");
            }

            var response = await PostAsync(client, "/api/auth/login");

            response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            response.Headers.RetryAfter.Should().NotBeNull();
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            body.GetProperty("status").GetInt32().Should().Be(429);
            body.GetProperty("detail").GetString().Should().Be("Too many requests. Try again later.");
        }

        [Fact]
        public async Task The_limit_resets_after_the_window()
        {
            await using var factory = new BirthdayApiFactory(_database, authPermitLimit: Limit, authWindowSeconds: 2);
            var client = factory.CreateClient();
            // Start the app first (not rate limited), so startup time doesn't count against the short window.
            await client.GetAsync("/api/auth/me");

            for (var i = 0; i < Limit; i++)
            {
                await PostAsync(client, "/api/auth/login");
            }
            (await PostAsync(client, "/api/auth/login")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

            await Task.Delay(TimeSpan.FromSeconds(2.5));

            (await PostAsync(client, "/api/auth/login")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Other_routes_are_not_limited()
        {
            var user = await _factory.CreateUserAsync("user@example.test");
            var client = _factory.CreateClientFor(user);

            for (var i = 0; i <= Limit * 2; i++)
            {
                (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
            }
        }
    }
}
