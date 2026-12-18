using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class UpdateWishTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public UpdateWishTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Owner_update_is_stored_and_returned()
        {
            var owner = await _factory.CreateUserAsync("owner@example.test");
            var client = _factory.CreateClientFor(owner);
            var created = await client.PostAsJsonAsync("/api/wishes", new { title = "Old", link = "https://example.com/old" });
            using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            var id = createdBody.RootElement.GetProperty("id").GetInt32();

            var response = await client.PutAsJsonAsync($"/api/wishes/{id}", new
            {
                title = "New",
                description = "Updated",
                link = "https://example.com/new"
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var updated = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            updated.RootElement.GetProperty("id").GetInt32().Should().Be(id);

            using var stored = JsonDocument.Parse(await client.GetStringAsync($"/api/wishes/{id}"));
            stored.RootElement.GetProperty("title").GetString().Should().Be("New");
            stored.RootElement.GetProperty("description").GetString().Should().Be("Updated");
            stored.RootElement.GetProperty("link").GetString().Should().Be("https://example.com/new");
        }
    }
}
