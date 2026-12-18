using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class WishValidationTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public WishValidationTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Adding_a_wish_with_a_javascript_link_returns_400_and_saves_nothing()
        {
            var user = await _factory.CreateUserAsync("owner@example.test");
            var client = _factory.CreateClientFor(user);

            var response = await client.PostAsJsonAsync("/api/wishes", new
            {
                title = "Book",
                link = "javascript:alert(document.cookie)"
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("errors").TryGetProperty("Link", out _).Should().BeTrue();

            await using var db = _database.CreateDbContext();
            (await db.WishItems.CountAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Adding_a_valid_wish_succeeds()
        {
            var user = await _factory.CreateUserAsync("owner@example.test");
            var client = _factory.CreateClientFor(user);

            var response = await client.PostAsJsonAsync("/api/wishes", new
            {
                title = "Book",
                link = "https://example.com/book"
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            await using var db = _database.CreateDbContext();
            (await db.WishItems.CountAsync()).Should().Be(1);
        }
    }
}
