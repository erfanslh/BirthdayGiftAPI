using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// When the owner changes a wish after it was booked, only its booker is told
    /// ("updated after you booked"). The owner sees no difference.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class EditBookedTests : IAsyncLifetime
    {
        private const string Marker = "updatedAfterYouBooked";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _owner = null!;
        private HttpClient _ownerClient = null!;
        private HttpClient _booker = null!;
        private HttpClient _otherFriend = null!;

        public EditBookedTests(PostgresFixture database)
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

        private async Task<int> CreateWishAsync()
        {
            var response = await _ownerClient.PostAsJsonAsync("/api/wishes", new { title = "Lego", link = "https://example.com/old" });
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private async Task EditAsync(int id, string title = "Lego", string link = "https://example.com/new") =>
            (await _ownerClient.PutAsJsonAsync($"/api/wishes/{id}", new { title, link })).StatusCode.Should().Be(HttpStatusCode.OK);

        private async Task BookAsync(int id) =>
            (await _booker.PostAsync($"/api/wishes/{id}/booking", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        private async Task<bool> MarkerInBookingsAsync() =>
            JsonNode.Parse(await _booker.GetStringAsync("/api/bookings"))!.AsArray().Single()![Marker]!.GetValue<bool>();

        private async Task<bool> MarkerInFriendViewAsync(HttpClient viewer) =>
            JsonNode.Parse(await viewer.GetStringAsync($"/api/friends/{_owner.Id}/wishes"))!.AsArray().Single()![Marker]!.GetValue<bool>();

        [Fact]
        public async Task Edit_after_booking_is_marked_for_the_booker()
        {
            var id = await CreateWishAsync();
            await BookAsync(id);

            await EditAsync(id);

            (await MarkerInBookingsAsync()).Should().BeTrue();
            (await MarkerInFriendViewAsync(_booker)).Should().BeTrue();
        }

        [Fact]
        public async Task Edit_before_booking_is_not_marked()
        {
            var id = await CreateWishAsync();
            await EditAsync(id);

            await BookAsync(id);

            (await MarkerInBookingsAsync()).Should().BeFalse();
            (await MarkerInFriendViewAsync(_booker)).Should().BeFalse();
        }

        [Fact]
        public async Task Saving_without_changes_is_not_marked()
        {
            var id = await CreateWishAsync();
            await BookAsync(id);

            await EditAsync(id, link: "https://example.com/old");

            (await MarkerInBookingsAsync()).Should().BeFalse();
        }

        [Fact]
        public async Task Other_friends_never_see_the_marker()
        {
            var id = await CreateWishAsync();
            await BookAsync(id);

            await EditAsync(id);

            (await MarkerInFriendViewAsync(_otherFriend)).Should().BeFalse();
        }

        [Fact]
        public async Task Booking_again_after_unbooking_clears_the_marker()
        {
            var id = await CreateWishAsync();
            await BookAsync(id);
            await EditAsync(id);
            (await _booker.DeleteAsync($"/api/wishes/{id}/booking")).StatusCode.Should().Be(HttpStatusCode.OK);

            await BookAsync(id);

            (await MarkerInBookingsAsync()).Should().BeFalse();
        }

        [Fact]
        public async Task Owner_sees_an_edited_booked_wish_like_an_edited_unbooked_one()
        {
            var booked = await CreateWishAsync();
            var unbooked = await CreateWishAsync();
            await BookAsync(booked);
            await EditAsync(booked);
            await EditAsync(unbooked);

            var bookedBody = JsonNode.Parse(await _ownerClient.GetStringAsync($"/api/wishes/{booked}"))!.AsObject();
            var unbookedBody = JsonNode.Parse(await _ownerClient.GetStringAsync($"/api/wishes/{unbooked}"))!.AsObject();
            bookedBody.Remove("id");
            unbookedBody.Remove("id");

            bookedBody.ToJsonString().Should().Be(unbookedBody.ToJsonString());
        }
    }
}
