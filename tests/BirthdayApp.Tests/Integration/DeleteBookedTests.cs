using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Deleting a wish is a soft delete: it disappears for the owner and friends, but its booker
    /// still sees it, marked as removed by the owner. The owner learns nothing about the booking.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class DeleteBookedTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _owner = null!;
        private HttpClient _ownerClient = null!;
        private HttpClient _booker = null!;
        private HttpClient _otherFriend = null!;

        public DeleteBookedTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _owner = await _factory.CreateUserAsync("owner@example.test", "Olivia");
            var booker = await _factory.CreateUserAsync("booker@example.test");
            var otherFriend = await _factory.CreateUserAsync("other@example.test");
            await using (var db = _database.CreateDbContext())
            {
                db.Friendships.AddRange(
                    new Friendship { RequesterId = _owner.Id, ReceiverId = booker.Id, Status = FriendshipStatus.Accepted },
                    new Friendship { RequesterId = _owner.Id, ReceiverId = otherFriend.Id, Status = FriendshipStatus.Accepted });
                await db.SaveChangesAsync();
            }
            _ownerClient = _factory.CreateClientFor(_owner);
            _booker = _factory.CreateClientFor(booker);
            _otherFriend = _factory.CreateClientFor(otherFriend);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> CreateWishAsync(string title)
        {
            var response = await _ownerClient.PostAsJsonAsync("/api/wishes", new { title, link = "https://example.com/gift" });
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private async Task<int> CreateBookedWishAsync(string title)
        {
            var id = await CreateWishAsync(title);
            (await _booker.PostAsync($"/api/wishes/{id}/booking", null)).StatusCode.Should().Be(HttpStatusCode.OK);
            return id;
        }

        private static async Task<JsonArray> GetArrayAsync(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray();
        }

        private static async Task<JsonObject> DeleteBodyWithoutIdAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.Remove("id");
            return body;
        }

        [Fact]
        public async Task Owner_gets_the_same_delete_response_for_booked_and_unbooked_wishes()
        {
            var booked = await CreateBookedWishAsync("Book");
            var unbooked = await CreateWishAsync("Book");

            var bookedBody = await DeleteBodyWithoutIdAsync(await _ownerClient.DeleteAsync($"/api/wishes/{booked}"));
            var unbookedBody = await DeleteBodyWithoutIdAsync(await _ownerClient.DeleteAsync($"/api/wishes/{unbooked}"));

            bookedBody.ToJsonString().Should().Be(unbookedBody.ToJsonString());
        }

        [Fact]
        public async Task Deleted_wish_disappears_for_the_owner_and_friends()
        {
            var id = await CreateBookedWishAsync("Book");

            await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            (await GetArrayAsync(_ownerClient, "/api/wishes")).Should().BeEmpty();
            (await _ownerClient.GetAsync($"/api/wishes/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await GetArrayAsync(_otherFriend, $"/api/friends/{_owner.Id}/wishes")).Should().BeEmpty();
            (await GetArrayAsync(_booker, $"/api/friends/{_owner.Id}/wishes")).Should().BeEmpty();
        }

        [Fact]
        public async Task Delete_keeps_the_row_and_marks_it_deleted()
        {
            var id = await CreateWishAsync("Book");

            await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            await using var db = _database.CreateDbContext();
            (await db.WishItems.IgnoreQueryFilters().CountAsync(w => w.Id == id)).Should().Be(1);
            (await db.WishItems.CountAsync(w => w.Id == id)).Should().Be(0);
        }

        [Fact]
        public async Task Booker_still_sees_a_deleted_wish_marked_removed_by_owner()
        {
            var deleted = await CreateBookedWishAsync("Book");
            var active = await CreateBookedWishAsync("Pen");

            await _ownerClient.DeleteAsync($"/api/wishes/{deleted}");

            var bookings = await GetArrayAsync(_booker, "/api/bookings");
            bookings.Should().HaveCount(2);
            var removed = bookings.Single(b => b!["wishId"]!.GetValue<int>() == deleted)!;
            removed["title"]!.GetValue<string>().Should().Be("Book");
            removed["removedByOwner"]!.GetValue<bool>().Should().BeTrue();
            bookings.Single(b => b!["wishId"]!.GetValue<int>() == active)!["removedByOwner"]!.GetValue<bool>().Should().BeFalse();
        }

        [Fact]
        public async Task Booking_a_deleted_wish_returns_404()
        {
            var id = await CreateWishAsync("Book");
            await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            var response = await _otherFriend.PostAsync($"/api/wishes/{id}/booking", null);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Unbooking_a_deleted_wish_returns_404()
        {
            var id = await CreateBookedWishAsync("Book");
            await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            var response = await _booker.DeleteAsync($"/api/wishes/{id}/booking");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Deleting_twice_returns_404()
        {
            var id = await CreateWishAsync("Book");
            await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            var response = await _ownerClient.DeleteAsync($"/api/wishes/{id}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }
}
