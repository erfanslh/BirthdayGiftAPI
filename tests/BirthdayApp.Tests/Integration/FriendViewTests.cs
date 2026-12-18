using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Friends see every wish with its booking state and whether they booked it, never who booked it.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FriendViewTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _owner = null!;
        private HttpClient _ownerClient = null!;
        private HttpClient _booker = null!;
        private HttpClient _otherFriend = null!;

        public FriendViewTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _owner = await _factory.CreateUserAsync("owner@example.test");
            var booker = await _factory.CreateUserAsync("booker@example.test");
            var otherFriend = await _factory.CreateUserAsync("other@example.test");
            await using (var db = _database.CreateDbContext())
            {
                db.Friendships.AddRange(
                    new Friendship { RequesterId = _owner.Id, ReceiverId = booker.Id, Status = FriendshipStatus.Accepted },
                    new Friendship { RequesterId = otherFriend.Id, ReceiverId = _owner.Id, Status = FriendshipStatus.Accepted });
                await db.SaveChangesAsync();
            }
            _ownerClient = _factory.CreateClientFor(_owner);
            _booker = _factory.CreateClientFor(booker);
            _otherFriend = _factory.CreateClientFor(otherFriend);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> CreateWishAsync(string title)
        {
            var response = await _ownerClient.PostAsJsonAsync("/api/wishes", new { title });
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private async Task<JsonArray> FriendListAsync(HttpClient client) =>
            JsonNode.Parse(await client.GetStringAsync($"/api/friends/{_owner.Id}/wishes"))!.AsArray();

        private static JsonObject Wish(JsonArray list, int id) =>
            list.Single(w => w!["id"]!.GetValue<int>() == id)!.AsObject();

        [Fact]
        public async Task Booker_still_sees_the_wish_they_booked()
        {
            var id = await CreateWishAsync("Book");
            (await _booker.PostAsync($"/api/wishes/{id}/booking", null)).StatusCode.Should().Be(HttpStatusCode.OK);

            var wish = Wish(await FriendListAsync(_booker), id);

            wish["isBooked"]!.GetValue<bool>().Should().BeTrue();
            wish["bookedByMe"]!.GetValue<bool>().Should().BeTrue();
        }

        [Fact]
        public async Task Other_friends_see_it_is_booked_but_not_by_whom()
        {
            var booked = await CreateWishAsync("Book");
            var free = await CreateWishAsync("Pen");
            await _booker.PostAsync($"/api/wishes/{booked}/booking", null);

            var list = await FriendListAsync(_otherFriend);

            list.Should().HaveCount(2);
            Wish(list, booked)["isBooked"]!.GetValue<bool>().Should().BeTrue();
            Wish(list, booked)["bookedByMe"]!.GetValue<bool>().Should().BeFalse();
            Wish(list, free)["isBooked"]!.GetValue<bool>().Should().BeFalse();
            foreach (var wish in list)
            {
                wish!.AsObject().ContainsKey("bookedByUser").Should().BeFalse();
                wish.AsObject().ContainsKey("ownerId").Should().BeFalse();
            }
        }

        [Fact]
        public async Task Booking_response_does_not_contain_the_booker_id()
        {
            var id = await CreateWishAsync("Book");

            var response = await _booker.PostAsync($"/api/wishes/{id}/booking", null);

            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.ContainsKey("bookedByUser").Should().BeFalse();
            body["bookedByMe"]!.GetValue<bool>().Should().BeTrue();
        }

        [Fact]
        public async Task Friend_without_wishes_returns_an_empty_list()
        {
            var response = await _booker.GetAsync($"/api/friends/{_owner.Id}/wishes");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray().Should().BeEmpty();
        }
    }
}
