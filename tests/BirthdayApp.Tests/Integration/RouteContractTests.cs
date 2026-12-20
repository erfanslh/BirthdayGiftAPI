using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Pins the public URL contract the frontend depends on.
    /// If this fails, a route was added, removed or renamed: update the frontend and this list together.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class RouteContractTests : IAsyncLifetime
    {
        private static readonly string[] ExpectedRoutes =
        [
            "POST api/auth/register",
            "POST api/auth/login",
            "POST api/auth/verify",
            "POST api/auth/resend",
            "POST api/auth/google",
            "GET api/auth/me",
            "GET api/users",
            "PUT api/users/me/profile",

            "GET api/wishes",
            "POST api/wishes",
            "GET api/wishes/{id}",
            "PUT api/wishes/{id}",
            "DELETE api/wishes/{id}",
            "POST api/wishes/{id}/booking",
            "DELETE api/wishes/{id}/booking",

            "GET api/bookings",

            "GET api/friends",
            "GET api/friends/birthdays",
            "DELETE api/friends/{friendId}",
            "GET api/friends/{friendId}/wishes",
            "GET api/friends/requests",
            "POST api/friends/requests/{receiverId}",
            "DELETE api/friends/requests/{receiverId}",
            "POST api/friends/requests/{id}/accept",
            "POST api/friends/requests/{id}/reject",

            "GET health",
            "HEAD health",
        ];

        private readonly BirthdayApiFactory _factory;

        public RouteContractTests(PostgresFixture database)
        {
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public void Api_exposes_exactly_the_agreed_routes()
        {
            var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

            var actual = endpoints
                .OfType<RouteEndpoint>()
                .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                    .Select(method => $"{method} {e.RoutePattern.RawText!.TrimStart('/')}"));

            actual.Should().BeEquivalentTo(ExpectedRoutes);
        }
    }
}
