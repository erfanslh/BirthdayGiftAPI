using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class MyBookingsTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _owner = null!;
        private HttpClient _ownerClient = null!;
        private HttpClient _friendA = null!;
        private HttpClient _friendB = null!;

        public MyBookingsTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _owner = await _factory.CreateUserAsync("owner@example.test", "Olivia");
            var friendA = await _factory.CreateUserAsync("a@example.test");
            var friendB = await _factory.CreateUserAsync("b@example.test");
            await using (var db = _database.CreateDbContext())
            {
                db.Friendships.AddRange(
                    new Friendship { RequesterId = _owner.Id, ReceiverId = friendA.Id, Status = FriendshipStatus.Accepted },
                    new Friendship { RequesterId = _owner.Id, ReceiverId = friendB.Id, Status = FriendshipStatus.Accepted });
                await db.SaveChangesAsync();
            }
            _ownerClient = _factory.CreateClientFor(_owner);
            _friendA = _factory.CreateClientFor(friendA);
            _friendB = _factory.CreateClientFor(friendB);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> CreateWishAsync(string title)
        {
            var response = await _ownerClient.PostAsJsonAsync("/api/wishes", new { title, link = "https://example.com/" + title });
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private static async Task<JsonArray> BookingsOfAsync(HttpClient client)
        {
            var response = await client.GetAsync("/api/bookings");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray();
        }

        [Fact]
        public async Task Each_friend_sees_only_their_own_bookings_with_the_owner()
        {
            var book = await CreateWishAsync("Book");
            var pen = await CreateWishAsync("Pen");
            await _friendA.PostAsync($"/api/wishes/{book}/booking", null);
            await _friendB.PostAsync($"/api/wishes/{pen}/booking", null);

            var bookingsOfA = await BookingsOfAsync(_friendA);

            bookingsOfA.Should().HaveCount(1);
            var booking = bookingsOfA[0]!;
            booking["wishId"]!.GetValue<int>().Should().Be(book);
            booking["title"]!.GetValue<string>().Should().Be("Book");
            booking["link"]!.GetValue<string>().Should().Be("https://example.com/Book");
            booking["ownerId"]!.GetValue<string>().Should().Be(_owner.Id);
            booking["ownerName"]!.GetValue<string>().Should().Be("Olivia");
            booking["ownerBirthDate"]!.GetValue<string>().Should().Be("1990-01-01");
            (await BookingsOfAsync(_friendB)).Single()!["wishId"]!.GetValue<int>().Should().Be(pen);
        }

        [Fact]
        public async Task Owner_sees_nothing_about_bookings_on_their_wishes()
        {
            var id = await CreateWishAsync("Book");
            await _friendA.PostAsync($"/api/wishes/{id}/booking", null);

            (await BookingsOfAsync(_ownerClient)).Should().BeEmpty();
        }

        [Fact]
        public async Task Unbooked_wish_leaves_the_list()
        {
            var id = await CreateWishAsync("Book");
            await _friendA.PostAsync($"/api/wishes/{id}/booking", null);
            await _friendA.DeleteAsync($"/api/wishes/{id}/booking");

            (await BookingsOfAsync(_friendA)).Should().BeEmpty();
        }

        [Fact]
        public async Task Bookings_are_sorted_by_owner_name_then_title()
        {
            var zebra = await CreateWishAsync("Zebra");
            var apple = await CreateWishAsync("Apple");
            await _friendA.PostAsync($"/api/wishes/{zebra}/booking", null);
            await _friendA.PostAsync($"/api/wishes/{apple}/booking", null);

            var titles = (await BookingsOfAsync(_friendA)).Select(b => b!["title"]!.GetValue<string>());

            titles.Should().Equal("Apple", "Zebra");
        }
    }
}
