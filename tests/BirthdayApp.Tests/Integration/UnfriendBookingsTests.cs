using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Ending a friendship releases the bookings between the two users, in both directions,
    /// and leaves every other booking alone.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class UnfriendBookingsTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _alice = null!;
        private ApplicationUser _bob = null!;
        private ApplicationUser _carol = null!;
        private HttpClient _aliceClient = null!;
        private HttpClient _bobClient = null!;
        private HttpClient _carolClient = null!;

        public UnfriendBookingsTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _alice = await _factory.CreateUserAsync("alice@example.test", "Alice");
            _bob = await _factory.CreateUserAsync("bob@example.test", "Bob");
            _carol = await _factory.CreateUserAsync("carol@example.test", "Carol");
            await using (var db = _database.CreateDbContext())
            {
                db.Friendships.AddRange(
                    new Friendship { RequesterId = _alice.Id, ReceiverId = _bob.Id, Status = FriendshipStatus.Accepted },
                    new Friendship { RequesterId = _alice.Id, ReceiverId = _carol.Id, Status = FriendshipStatus.Accepted },
                    new Friendship { RequesterId = _bob.Id, ReceiverId = _carol.Id, Status = FriendshipStatus.Accepted });
                await db.SaveChangesAsync();
            }
            _aliceClient = _factory.CreateClientFor(_alice);
            _bobClient = _factory.CreateClientFor(_bob);
            _carolClient = _factory.CreateClientFor(_carol);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private static async Task<int> CreateWishAsync(HttpClient owner, string title)
        {
            var response = await owner.PostAsJsonAsync("/api/wishes", new { title });
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private static async Task BookAsync(HttpClient booker, int wishId) =>
            (await booker.PostAsync($"/api/wishes/{wishId}/booking", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        private async Task<WishItem> StoredWishAsync(int id)
        {
            await using var db = _database.CreateDbContext();
            return await db.WishItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(w => w.Id == id);
        }

        private async Task UnfriendAsync(HttpClient client, string friendId) =>
            (await client.DeleteAsync($"/api/friends/{friendId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        [Fact]
        public async Task Unfriend_releases_bookings_in_both_directions()
        {
            var alicesWish = await CreateWishAsync(_aliceClient, "Book");
            var bobsWish = await CreateWishAsync(_bobClient, "Pen");
            await BookAsync(_bobClient, alicesWish);
            await BookAsync(_aliceClient, bobsWish);

            await UnfriendAsync(_aliceClient, _bob.Id);

            foreach (var wish in new[] { await StoredWishAsync(alicesWish), await StoredWishAsync(bobsWish) })
            {
                wish.IsBooked.Should().BeFalse();
                wish.BookedByUser.Should().BeNull();
            }
        }

        [Fact]
        public async Task Released_wish_can_be_booked_by_another_friend()
        {
            var alicesWish = await CreateWishAsync(_aliceClient, "Book");
            await BookAsync(_bobClient, alicesWish);

            await UnfriendAsync(_bobClient, _alice.Id);

            await BookAsync(_carolClient, alicesWish);
        }

        [Fact]
        public async Task Former_friend_no_longer_sees_the_booking()
        {
            var alicesWish = await CreateWishAsync(_aliceClient, "Book");
            await BookAsync(_bobClient, alicesWish);

            await UnfriendAsync(_aliceClient, _bob.Id);

            var bookings = JsonNode.Parse(await _bobClient.GetStringAsync("/api/bookings"))!.AsArray();
            bookings.Should().BeEmpty();
        }

        [Fact]
        public async Task Bookings_with_other_friends_stay()
        {
            var alicesWish = await CreateWishAsync(_aliceClient, "Book");
            var carolsWish = await CreateWishAsync(_carolClient, "Pen");
            await BookAsync(_carolClient, alicesWish);
            await BookAsync(_bobClient, carolsWish);

            await UnfriendAsync(_aliceClient, _bob.Id);

            (await StoredWishAsync(alicesWish)).BookedByUser.Should().Be(_carol.Id);
            (await StoredWishAsync(carolsWish)).BookedByUser.Should().Be(_bob.Id);
        }

        [Fact]
        public async Task Unfriend_also_releases_a_wish_the_owner_deleted()
        {
            var alicesWish = await CreateWishAsync(_aliceClient, "Book");
            await BookAsync(_bobClient, alicesWish);
            await _aliceClient.DeleteAsync($"/api/wishes/{alicesWish}");

            await UnfriendAsync(_aliceClient, _bob.Id);

            (await StoredWishAsync(alicesWish)).BookedByUser.Should().BeNull();
        }
    }
}
