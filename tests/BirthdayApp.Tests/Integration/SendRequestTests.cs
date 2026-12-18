using System.Net;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class SendRequestTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public SendRequestTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> CountFriendshipsAsync()
        {
            await using var db = _database.CreateDbContext();
            return await db.Friendships.CountAsync();
        }

        [Fact]
        public async Task Request_to_yourself_returns_400()
        {
            var me = await _factory.CreateUserAsync("me@example.test");

            var response = await _factory.CreateClientFor(me).PostAsync($"/api/friends/requests/{me.Id}", null);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await CountFriendshipsAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Request_to_unknown_user_returns_404()
        {
            var me = await _factory.CreateUserAsync("me@example.test");

            var response = await _factory.CreateClientFor(me).PostAsync("/api/friends/requests/no-such-user", null);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await CountFriendshipsAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Second_request_to_the_same_user_returns_409()
        {
            var me = await _factory.CreateUserAsync("me@example.test");
            var friend = await _factory.CreateUserAsync("friend@example.test");
            var client = _factory.CreateClientFor(me);
            (await client.PostAsync($"/api/friends/requests/{friend.Id}", null)).StatusCode.Should().Be(HttpStatusCode.OK);

            var response = await client.PostAsync($"/api/friends/requests/{friend.Id}", null);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await CountFriendshipsAsync()).Should().Be(1);
        }

        [Fact]
        public async Task Request_back_to_someone_who_already_asked_you_returns_409()
        {
            var me = await _factory.CreateUserAsync("me@example.test");
            var friend = await _factory.CreateUserAsync("friend@example.test");
            (await _factory.CreateClientFor(friend).PostAsync($"/api/friends/requests/{me.Id}", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var response = await _factory.CreateClientFor(me).PostAsync($"/api/friends/requests/{friend.Id}", null);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await CountFriendshipsAsync()).Should().Be(1);
        }
    }
}
