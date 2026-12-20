using System.Net;
using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Either friend can end a friendship; only the requester can undo a pending request.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class UnfriendTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _requester = null!;
        private ApplicationUser _receiver = null!;
        private ApplicationUser _stranger = null!;

        public UnfriendTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _requester = await _factory.CreateUserAsync("requester@example.test");
            _receiver = await _factory.CreateUserAsync("receiver@example.test");
            _stranger = await _factory.CreateUserAsync("stranger@example.test");
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task InsertFriendshipAsync(FriendshipStatus status)
        {
            await using var db = _database.CreateDbContext();
            db.Friendships.Add(new Friendship { RequesterId = _requester.Id, ReceiverId = _receiver.Id, Status = status });
            await db.SaveChangesAsync();
        }

        private async Task<int> CountFriendshipsAsync()
        {
            await using var db = _database.CreateDbContext();
            return await db.Friendships.CountAsync();
        }

        [Fact]
        public async Task Original_requester_can_unfriend()
        {
            await InsertFriendshipAsync(FriendshipStatus.Accepted);

            var response = await _factory.CreateClientFor(_requester).DeleteAsync($"/api/friends/{_receiver.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await CountFriendshipsAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Original_receiver_can_unfriend()
        {
            await InsertFriendshipAsync(FriendshipStatus.Accepted);

            var response = await _factory.CreateClientFor(_receiver).DeleteAsync($"/api/friends/{_requester.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await CountFriendshipsAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Stranger_cannot_unfriend_and_gets_404()
        {
            await InsertFriendshipAsync(FriendshipStatus.Accepted);

            var response = await _factory.CreateClientFor(_stranger).DeleteAsync($"/api/friends/{_receiver.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await CountFriendshipsAsync()).Should().Be(1);
        }

        [Fact]
        public async Task Unfriending_a_pending_request_returns_404()
        {
            await InsertFriendshipAsync(FriendshipStatus.Pending);

            var response = await _factory.CreateClientFor(_requester).DeleteAsync($"/api/friends/{_receiver.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await CountFriendshipsAsync()).Should().Be(1);
        }

        [Fact]
        public async Task Requester_can_undo_a_pending_request()
        {
            await InsertFriendshipAsync(FriendshipStatus.Pending);

            var response = await _factory.CreateClientFor(_requester).DeleteAsync($"/api/friends/requests/{_receiver.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await CountFriendshipsAsync()).Should().Be(0);
        }

        [Fact]
        public async Task Receiver_cannot_undo_the_request_and_gets_404()
        {
            await InsertFriendshipAsync(FriendshipStatus.Pending);

            var response = await _factory.CreateClientFor(_receiver).DeleteAsync($"/api/friends/requests/{_requester.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await CountFriendshipsAsync()).Should().Be(1);
        }
    }
}
