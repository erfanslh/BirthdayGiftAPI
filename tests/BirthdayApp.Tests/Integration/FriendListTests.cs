using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// The friends list and the pending requests show the other user, never the raw friendship row.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FriendListTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _me = null!;
        private HttpClient _client = null!;

        public FriendListTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _me = await _factory.CreateUserAsync("me@example.test");
            _client = _factory.CreateClientFor(_me);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<ApplicationUser> CreateUserAsync(string email, string firstName, string lastName, DateOnly? birthDate = null)
        {
            var user = await _factory.CreateUserAsync(email, firstName);
            await using var db = _database.CreateDbContext();
            var stored = await db.Users.FindAsync(user.Id);
            stored!.LastName = lastName;
            stored.BirthDate = birthDate;
            await db.SaveChangesAsync();
            return stored;
        }

        private async Task<Friendship> InsertAsync(ApplicationUser from, ApplicationUser to, FriendshipStatus status, DateTime? createdAt = null)
        {
            await using var db = _database.CreateDbContext();
            var friendship = new Friendship { RequesterId = from.Id, ReceiverId = to.Id, Status = status };
            if (createdAt is not null)
            {
                friendship.CreatedAt = createdAt.Value;
            }
            db.Friendships.Add(friendship);
            await db.SaveChangesAsync();
            return friendship;
        }

        private async Task<JsonArray> FriendsAsync() =>
            JsonNode.Parse(await _client.GetStringAsync("/api/friends"))!.AsArray();

        private async Task<JsonObject> RequestsAsync() =>
            JsonNode.Parse(await _client.GetStringAsync("/api/friends/requests"))!.AsObject();

        private static string[] Ids(JsonArray list, string property) =>
            list.Select(x => x![property]!.GetValue<string>()).ToArray();

        #region Friends

        [Fact]
        public async Task Friend_is_shown_as_the_other_user()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee", new DateOnly(1995, 3, 14));
            await InsertAsync(_me, ann, FriendshipStatus.Accepted);

            var friend = (await FriendsAsync()).Single()!.AsObject();

            friend.Select(p => p.Key).Should().BeEquivalentTo("id", "firstName", "lastName", "birthDate");
            friend["id"]!.GetValue<string>().Should().Be(ann.Id);
            friend["firstName"]!.GetValue<string>().Should().Be("Ann");
            friend["lastName"]!.GetValue<string>().Should().Be("Lee");
            friend["birthDate"]!.GetValue<string>().Should().Be("1995-03-14");
        }

        [Fact]
        public async Task Friends_from_both_directions_are_listed()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(_me, ann, FriendshipStatus.Accepted);
            await InsertAsync(bob, _me, FriendshipStatus.Accepted);

            Ids(await FriendsAsync(), "id").Should().BeEquivalentTo(ann.Id, bob.Id);
        }

        [Theory]
        [InlineData(FriendshipStatus.Pending)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task Only_accepted_friends_are_listed(FriendshipStatus status)
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            await InsertAsync(_me, ann, status);

            (await FriendsAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Friendships_between_other_users_are_not_listed()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(ann, bob, FriendshipStatus.Accepted);

            (await FriendsAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Friends_are_sorted_by_first_name_then_last_name()
        {
            var zoeAdams = await CreateUserAsync("zoe@example.test", "Zoe", "Adams");
            var annStone = await CreateUserAsync("ann.stone@example.test", "Ann", "Stone");
            var annLee = await CreateUserAsync("ann.lee@example.test", "Ann", "Lee");
            await InsertAsync(_me, zoeAdams, FriendshipStatus.Accepted);
            await InsertAsync(annStone, _me, FriendshipStatus.Accepted);
            await InsertAsync(_me, annLee, FriendshipStatus.Accepted);

            Ids(await FriendsAsync(), "id").Should().Equal(annLee.Id, annStone.Id, zoeAdams.Id);
        }

        [Fact]
        public async Task Friend_without_a_birthday_has_a_null_birth_date()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee", birthDate: null);
            await InsertAsync(_me, ann, FriendshipStatus.Accepted);

            var friend = (await FriendsAsync()).Single()!.AsObject();

            friend.ContainsKey("birthDate").Should().BeTrue();
            friend["birthDate"].Should().BeNull();
        }

        [Fact]
        public async Task No_friends_returns_200_with_an_empty_list()
        {
            var response = await _client.GetAsync("/api/friends");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray().Should().BeEmpty();
        }

        #endregion

        #region Requests

        [Fact]
        public async Task Requests_are_split_into_incoming_and_outgoing()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(ann, _me, FriendshipStatus.Pending);
            await InsertAsync(_me, bob, FriendshipStatus.Pending);

            var requests = await RequestsAsync();

            Ids(requests["incoming"]!.AsArray(), "userId").Should().Equal(ann.Id);
            Ids(requests["outgoing"]!.AsArray(), "userId").Should().Equal(bob.Id);
        }

        [Fact]
        public async Task Request_item_has_the_request_id_and_the_other_user()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var sentAt = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc);
            var request = await InsertAsync(ann, _me, FriendshipStatus.Pending, sentAt);

            var item = (await RequestsAsync())["incoming"]!.AsArray().Single()!.AsObject();

            item.Select(p => p.Key).Should().BeEquivalentTo("requestId", "userId", "firstName", "lastName", "sentAt");
            item["requestId"]!.GetValue<int>().Should().Be(request.Id);
            item["userId"]!.GetValue<string>().Should().Be(ann.Id);
            item["firstName"]!.GetValue<string>().Should().Be("Ann");
            item["lastName"]!.GetValue<string>().Should().Be("Lee");
            item["sentAt"]!.GetValue<DateTime>().ToUniversalTime().Should().Be(sentAt);
        }

        [Theory]
        [InlineData(FriendshipStatus.Accepted)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task Only_pending_requests_are_listed(FriendshipStatus status)
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(ann, _me, status);
            await InsertAsync(_me, bob, status);

            var requests = await RequestsAsync();

            requests["incoming"]!.AsArray().Should().BeEmpty();
            requests["outgoing"]!.AsArray().Should().BeEmpty();
        }

        [Fact]
        public async Task Requests_between_other_users_are_not_listed()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(ann, bob, FriendshipStatus.Pending);

            var requests = await RequestsAsync();

            requests["incoming"]!.AsArray().Should().BeEmpty();
            requests["outgoing"]!.AsArray().Should().BeEmpty();
        }

        [Fact]
        public async Task Requests_are_sorted_newest_first()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(ann, _me, FriendshipStatus.Pending, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
            await InsertAsync(bob, _me, FriendshipStatus.Pending, new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc));

            Ids((await RequestsAsync())["incoming"]!.AsArray(), "userId").Should().Equal(bob.Id, ann.Id);
        }

        [Fact]
        public async Task No_requests_returns_200_with_two_empty_lists()
        {
            var response = await _client.GetAsync("/api/friends/requests");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var requests = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            requests["incoming"]!.AsArray().Should().BeEmpty();
            requests["outgoing"]!.AsArray().Should().BeEmpty();
        }

        [Fact]
        public async Task Sending_a_request_returns_it_as_an_outgoing_item()
        {
            var ann = await CreateUserAsync("ann@example.test", "Ann", "Lee");

            var response = await _client.PostAsync($"/api/friends/requests/{ann.Id}", null);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var sent = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            var listed = (await RequestsAsync())["outgoing"]!.AsArray().Single()!.AsObject();
            sent.Select(p => p.Key).Should().BeEquivalentTo("requestId", "userId", "firstName", "lastName", "sentAt");
            sent["requestId"]!.GetValue<int>().Should().Be(listed["requestId"]!.GetValue<int>());
            sent["userId"]!.GetValue<string>().Should().Be(ann.Id);
            sent["firstName"]!.GetValue<string>().Should().Be("Ann");
            sent["lastName"]!.GetValue<string>().Should().Be("Lee");
        }

        #endregion
    }
}
