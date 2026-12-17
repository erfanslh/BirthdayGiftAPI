using System.Net;
using System.Text.Json;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class ErrorResponseTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public ErrorResponseTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Missing_wish_returns_404_problem_details()
        {
            var user = await _factory.CreateUserAsync("owner@example.test");
            var client = _factory.CreateClientFor(user);

            var response = await client.GetAsync("/api/WishList/MyWishListByID/999");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("status").GetInt32().Should().Be(404);
        }
    }
}
