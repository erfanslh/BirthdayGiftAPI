using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Secure by default: every endpoint the API exposes needs a valid JWT,
    /// except the few that are explicitly public.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class AuthorizationTests : IAsyncLifetime
    {
        private static readonly string[] PublicRoutes =
        [
            "POST api/auth/register",
            "POST api/auth/login",
            "POST api/auth/verify",
            "POST api/auth/resend",
            "POST api/auth/google",
            "GET health",
            "HEAD health",
        ];

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public AuthorizationTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private IEnumerable<(string Method, string Route)> AllRoutes() =>
            _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                    .Select(method => (method, e.RoutePattern.RawText!.TrimStart('/'))));

        private static string FillRouteValues(string route) =>
            route.Replace("{id}", "1")
                 .Replace("{friendId}", "some-user-id")
                 .Replace("{receiverId}", "some-user-id");

        private static HttpRequestMessage CreateRequest(string method, string route) => new(new HttpMethod(method), "/" + FillRouteValues(route))
        {
            Content = method is "POST" or "PUT"
                ? new StringContent("{}", Encoding.UTF8, "application/json")
                : null
        };

        [Fact]
        public async Task Every_endpoint_except_the_public_ones_returns_401_without_a_token()
        {
            var client = _factory.CreateClient();
            var unprotected = new List<string>();

            foreach (var (method, route) in AllRoutes())
            {
                var name = $"{method} {route}";
                if (PublicRoutes.Contains(name))
                {
                    continue;
                }

                var response = await client.SendAsync(CreateRequest(method, route));
                if (response.StatusCode != HttpStatusCode.Unauthorized)
                {
                    unprotected.Add($"{name} -> {(int)response.StatusCode}");
                }
            }

            unprotected.Should().BeEmpty("every non-public endpoint must require a JWT");
        }

        [Fact]
        public async Task Public_endpoints_are_reachable_without_a_token()
        {
            var client = _factory.CreateClient();

            foreach (var name in PublicRoutes)
            {
                var (method, route) = (name.Split(' ')[0], name.Split(' ')[1]);

                var response = await client.SendAsync(CreateRequest(method, route));

                response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized, name);
            }
        }

        [Fact]
        public async Task Me_returns_the_email_of_the_token_owner()
        {
            var user = await _factory.CreateUserAsync("me@example.test");
            var client = _factory.CreateClientFor(user);

            var response = await client.GetAsync("/api/auth/me");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("email").GetString().Should().Be("me@example.test");
        }
    }
}
