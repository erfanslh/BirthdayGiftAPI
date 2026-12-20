using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Only the receiver of a friend request may accept or reject it.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FriendRequestAnswerTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public FriendRequestAnswerTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<(HttpClient Requester, HttpClient Receiver, HttpClient Stranger, int RequestId)> SendRequestAsync()
        {
            var requester = await _factory.CreateUserAsync("requester@example.test");
            var receiver = await _factory.CreateUserAsync("receiver@example.test");
            var stranger = await _factory.CreateUserAsync("stranger@example.test");
            var requesterClient = _factory.CreateClientFor(requester);

            var response = await requesterClient.PostAsync($"/api/friends/requests/{receiver.Id}", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

            return (requesterClient, _factory.CreateClientFor(receiver), _factory.CreateClientFor(stranger),
                body.RootElement.GetProperty("requestId").GetInt32());
        }

        private async Task<FriendshipStatus> StatusOfAsync(int requestId)
        {
            await using var db = _database.CreateDbContext();
            return (await db.Friendships.SingleAsync(f => f.Id == requestId)).Status;
        }

        [Theory]
        [InlineData("accept", FriendshipStatus.Accepted)]
        [InlineData("reject", FriendshipStatus.Rejected)]
        public async Task Receiver_can_answer_the_request(string action, FriendshipStatus expected)
        {
            var (_, receiver, _, requestId) = await SendRequestAsync();

            var response = await receiver.PostAsync($"/api/friends/requests/{requestId}/{action}", null);

            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await StatusOfAsync(requestId)).Should().Be(expected);
        }

        [Theory]
        [InlineData("accept")]
        [InlineData("reject")]
        public async Task Requester_cannot_answer_their_own_request(string action)
        {
            var (requester, _, _, requestId) = await SendRequestAsync();

            var response = await requester.PostAsync($"/api/friends/requests/{requestId}/{action}", null);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await StatusOfAsync(requestId)).Should().Be(FriendshipStatus.Pending);
        }

        [Theory]
        [InlineData("accept")]
        [InlineData("reject")]
        public async Task Third_user_cannot_answer_and_cannot_see_the_request(string action)
        {
            var (_, _, stranger, requestId) = await SendRequestAsync();

            var response = await stranger.PostAsync($"/api/friends/requests/{requestId}/{action}", null);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await StatusOfAsync(requestId)).Should().Be(FriendshipStatus.Pending);
        }
    }
}
