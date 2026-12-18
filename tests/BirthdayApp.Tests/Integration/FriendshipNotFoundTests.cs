using System.Net;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class FriendshipNotFoundTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public FriendshipNotFoundTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<HttpClient> CreateClientAsync()
        {
            var user = await _factory.CreateUserAsync("user@example.test");
            return _factory.CreateClientFor(user);
        }

        [Fact]
        public async Task Accepting_a_missing_request_returns_404()
        {
            var client = await CreateClientAsync();

            var response = await client.PostAsync("/api/Friendship/accept/999", null);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Rejecting_a_missing_request_returns_404()
        {
            var client = await CreateClientAsync();

            var response = await client.PostAsync("/api/Friendship/reject/999", null);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Unfriending_someone_who_is_not_a_friend_returns_404()
        {
            var client = await CreateClientAsync();
            var stranger = await _factory.CreateUserAsync("stranger@example.test");

            var response = await client.DeleteAsync($"/api/Friendship/Unfriend?receiverId={stranger.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }
}
