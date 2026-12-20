using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// GET /api/friends/birthdays lists accepted friends whose next birthday is coming up.
    /// The date edge cases (year end, 29 February) are covered with a fixed clock in BirthdayServiceTests;
    /// here the dates are relative to the real today.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class UpcomingBirthdaysTests : IAsyncLifetime
    {
        private const int Age = 28;

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _me = null!;
        private HttpClient _client = null!;

        public UpcomingBirthdaysTests(PostgresFixture database)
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

        private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

        // Someone whose next birthday is in `days` days and who turns 28 then.
        // 28 years back keeps the same leap-year status, so 29 February stays a real date.
        private static DateOnly BornForBirthdayIn(int days)
        {
            var next = Today.AddDays(days);
            return new DateOnly(next.Year - Age, next.Month, next.Day);
        }

        private async Task<ApplicationUser> CreateUserAsync(string email, string firstName, DateOnly? birthDate)
        {
            var user = await _factory.CreateUserAsync(email, firstName);
            await using var db = _database.CreateDbContext();
            var stored = await db.Users.FindAsync(user.Id);
            stored!.LastName = "Stone";
            stored.BirthDate = birthDate;
            await db.SaveChangesAsync();
            return stored;
        }

        private async Task InsertAsync(ApplicationUser from, ApplicationUser to, FriendshipStatus status)
        {
            await using var db = _database.CreateDbContext();
            db.Friendships.Add(new Friendship { RequesterId = from.Id, ReceiverId = to.Id, Status = status });
            await db.SaveChangesAsync();
        }

        private async Task<ApplicationUser> FriendAsync(string email, string firstName, DateOnly? birthDate)
        {
            var friend = await CreateUserAsync(email, firstName, birthDate);
            await InsertAsync(friend, _me, FriendshipStatus.Accepted);
            return friend;
        }

        private async Task<JsonArray> BirthdaysAsync(string queryString = "")
        {
            var response = await _client.GetAsync($"/api/friends/birthdays{queryString}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsArray();
        }

        private static string[] Ids(JsonArray items) => items.Select(x => x!["userId"]!.GetValue<string>()).ToArray();

        [Fact]
        public async Task A_friend_with_a_birthday_soon_is_listed_with_every_field()
        {
            var bob = await FriendAsync("bob@example.test", "Bob", BornForBirthdayIn(5));

            var item = (await BirthdaysAsync()).Single()!.AsObject();

            item.Select(p => p.Key).Should().BeEquivalentTo(
                "userId", "firstName", "lastName", "birthDate", "nextBirthday", "daysUntil", "turningAge");
            item["userId"]!.GetValue<string>().Should().Be(bob.Id);
            item["firstName"]!.GetValue<string>().Should().Be("Bob");
            item["lastName"]!.GetValue<string>().Should().Be("Stone");
            item["birthDate"]!.GetValue<string>().Should().Be(BornForBirthdayIn(5).ToString("yyyy-MM-dd"));
            item["nextBirthday"]!.GetValue<string>().Should().Be(Today.AddDays(5).ToString("yyyy-MM-dd"));
            item["daysUntil"]!.GetValue<int>().Should().Be(5);
            item["turningAge"]!.GetValue<int>().Should().Be(Age);
        }

        [Fact]
        public async Task Only_accepted_friends_are_listed_from_either_direction()
        {
            var asked = await CreateUserAsync("asked@example.test", "Asked", BornForBirthdayIn(5));
            await InsertAsync(_me, asked, FriendshipStatus.Accepted);
            var askedMe = await FriendAsync("askedme@example.test", "Askedme", BornForBirthdayIn(5));
            var pending = await CreateUserAsync("pending@example.test", "Pending", BornForBirthdayIn(5));
            await InsertAsync(_me, pending, FriendshipStatus.Pending);
            var rejected = await CreateUserAsync("rejected@example.test", "Rejected", BornForBirthdayIn(5));
            await InsertAsync(rejected, _me, FriendshipStatus.Rejected);
            var blocked = await CreateUserAsync("blocked@example.test", "Blocked", BornForBirthdayIn(5));
            await InsertAsync(_me, blocked, FriendshipStatus.Blocked);
            await CreateUserAsync("stranger@example.test", "Stranger", BornForBirthdayIn(5));

            Ids(await BirthdaysAsync()).Should().BeEquivalentTo(asked.Id, askedMe.Id);
        }

        [Fact]
        public async Task Friends_without_a_birthday_are_left_out()
        {
            await FriendAsync("bob@example.test", "Bob", null);

            (await BirthdaysAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Birthdays_are_sorted_soonest_first()
        {
            var later = await FriendAsync("later@example.test", "Ann", BornForBirthdayIn(20));
            var today = await FriendAsync("today@example.test", "Zed", BornForBirthdayIn(0));
            var soon = await FriendAsync("soon@example.test", "Bob", BornForBirthdayIn(3));

            Ids(await BirthdaysAsync()).Should().Equal(today.Id, soon.Id, later.Id);
        }

        [Fact]
        public async Task The_default_window_is_30_days()
        {
            var inside = await FriendAsync("in@example.test", "In", BornForBirthdayIn(30));
            await FriendAsync("out@example.test", "Out", BornForBirthdayIn(31));

            Ids(await BirthdaysAsync()).Should().Equal(inside.Id);
        }

        [Fact]
        public async Task Days_sets_the_window()
        {
            var inside = await FriendAsync("in@example.test", "In", BornForBirthdayIn(3));
            await FriendAsync("out@example.test", "Out", BornForBirthdayIn(4));

            Ids(await BirthdaysAsync("?days=3")).Should().Equal(inside.Id);
        }

        [Fact]
        public async Task No_upcoming_birthday_returns_200_with_an_empty_list()
        {
            (await BirthdaysAsync()).Should().BeEmpty();
        }

        [Theory]
        [InlineData("?days=0")]
        [InlineData("?days=366")]
        [InlineData("?days=abc")]
        public async Task Invalid_days_returns_400(string queryString)
        {
            var response = await _client.GetAsync($"/api/friends/birthdays{queryString}");

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }
}
