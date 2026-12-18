using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Surprise rule: no owner-facing response reveals whether a wish is booked or by whom.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class OwnerPrivacyTests : IAsyncLifetime
    {
        private static readonly string[] BookingKeys = ["isBooked", "bookedByUser"];

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private HttpClient _owner = null!;
        private HttpClient _friend = null!;

        public OwnerPrivacyTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            var owner = await _factory.CreateUserAsync("owner@example.test");
            var friend = await _factory.CreateUserAsync("friend@example.test");
            await using (var db = _database.CreateDbContext())
            {
                db.Friendships.Add(new Friendship { RequesterId = owner.Id, ReceiverId = friend.Id, Status = FriendshipStatus.Accepted });
                await db.SaveChangesAsync();
            }
            _owner = _factory.CreateClientFor(owner);
            _friend = _factory.CreateClientFor(friend);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> CreateWishAsync()
        {
            var response = await _owner.PostAsJsonAsync("/api/wishes", new { title = "Book" });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
        }

        private async Task FriendBooksAsync(int id)
        {
            (await _friend.PostAsync($"/api/wishes/{id}/booking", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        private static void ShouldHaveNoBookingKeys(JsonObject wish)
        {
            foreach (var key in BookingKeys)
            {
                wish.ContainsKey(key).Should().BeFalse($"the owner must not see '{key}'");
            }
        }

        private static async Task ShouldBeOwnerWishAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ShouldHaveNoBookingKeys(JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject());
        }

        [Fact]
        public async Task Adding_a_wish_returns_no_booking_fields()
        {
            var response = await _owner.PostAsJsonAsync("/api/wishes", new { title = "Book" });

            await ShouldBeOwnerWishAsync(response);
        }

        [Fact]
        public async Task My_wish_list_has_no_booking_fields_for_a_booked_wish()
        {
            await FriendBooksAsync(await CreateWishAsync());

            var list = JsonNode.Parse(await _owner.GetStringAsync("/api/wishes"))!.AsArray();

            list.Should().HaveCount(1);
            ShouldHaveNoBookingKeys(list[0]!.AsObject());
        }

        [Fact]
        public async Task Single_wish_update_and_delete_have_no_booking_fields_for_a_booked_wish()
        {
            var id = await CreateWishAsync();
            await FriendBooksAsync(id);

            await ShouldBeOwnerWishAsync(await _owner.GetAsync($"/api/wishes/{id}"));
            await ShouldBeOwnerWishAsync(await _owner.PutAsJsonAsync($"/api/wishes/{id}", new { title = "New" }));
            await ShouldBeOwnerWishAsync(await _owner.DeleteAsync($"/api/wishes/{id}"));
        }

        [Fact]
        public async Task Owner_booking_own_wish_gets_the_same_response_whether_or_not_it_is_booked()
        {
            var id = await CreateWishAsync();
            var unbooked = await _owner.PostAsync($"/api/wishes/{id}/booking", null);
            await FriendBooksAsync(id);

            var booked = await _owner.PostAsync($"/api/wishes/{id}/booking", null);

            booked.StatusCode.Should().Be(unbooked.StatusCode);
            (await BodyWithoutTraceIdAsync(booked)).Should().Be(await BodyWithoutTraceIdAsync(unbooked));
        }

        [Fact]
        public async Task Owner_unbooking_own_wish_gets_the_same_response_whether_or_not_it_is_booked()
        {
            var id = await CreateWishAsync();
            var unbooked = await _owner.DeleteAsync($"/api/wishes/{id}/booking");
            await FriendBooksAsync(id);

            var booked = await _owner.DeleteAsync($"/api/wishes/{id}/booking");

            booked.StatusCode.Should().Be(unbooked.StatusCode);
            (await BodyWithoutTraceIdAsync(booked)).Should().Be(await BodyWithoutTraceIdAsync(unbooked));
        }

        [Fact]
        public async Task Booker_can_unbook_and_the_owner_cannot()
        {
            var id = await CreateWishAsync();
            await FriendBooksAsync(id);

            (await _owner.DeleteAsync($"/api/wishes/{id}/booking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await _friend.DeleteAsync($"/api/wishes/{id}/booking")).StatusCode.Should().Be(HttpStatusCode.OK);

            await using var db = _database.CreateDbContext();
            var wish = await db.WishItems.FindAsync(id);
            wish!.IsBooked.Should().BeFalse();
            wish.BookedByUser.Should().BeNull();
        }

        [Fact]
        public async Task Updating_someone_elses_wish_returns_404()
        {
            var id = await CreateWishAsync();

            var response = await _friend.PutAsJsonAsync($"/api/wishes/{id}", new { title = "Hacked" });

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // traceId is different for every request by design; everything else must match byte for byte.
        private static async Task<string> BodyWithoutTraceIdAsync(HttpResponseMessage response)
        {
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.Remove("traceId");
            return body.ToJsonString();
        }
    }
}
