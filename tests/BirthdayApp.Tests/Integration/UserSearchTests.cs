using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// GET /api/users finds people to add as friends: exact email or the start of a name,
    /// never the caller, unconfirmed or blocked users, and never anyone's email or birthday.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class UserSearchTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private ApplicationUser _me = null!;
        private HttpClient _client = null!;

        public UserSearchTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _me = await CreateUserAsync("me@example.test", "Ann", "Me");
            _client = _factory.CreateClientFor(_me);
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<ApplicationUser> CreateUserAsync(string email, string firstName, string lastName, bool confirmed = true)
        {
            var user = await _factory.CreateUserAsync(email, firstName);
            await using var db = _database.CreateDbContext();
            var stored = await db.Users.FindAsync(user.Id);
            stored!.LastName = lastName;
            stored.EmailConfirmed = confirmed;
            await db.SaveChangesAsync();
            return stored;
        }

        private async Task<Friendship> InsertAsync(ApplicationUser from, ApplicationUser to, FriendshipStatus status)
        {
            await using var db = _database.CreateDbContext();
            var friendship = new Friendship { RequesterId = from.Id, ReceiverId = to.Id, Status = status };
            db.Friendships.Add(friendship);
            await db.SaveChangesAsync();
            return friendship;
        }

        private async Task<JsonObject> SearchAsync(string queryString)
        {
            var response = await _client.GetAsync($"/api/users?{queryString}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        }

        private async Task<string[]> FoundIdsAsync(string query) =>
            (await SearchAsync($"query={Uri.EscapeDataString(query)}"))["items"]!.AsArray()
                .Select(x => x!["id"]!.GetValue<string>()).ToArray();

        private async Task<JsonObject> FoundAsync(ApplicationUser user) =>
            (await SearchAsync($"query={Uri.EscapeDataString(user.Email!)}"))["items"]!.AsArray().Single()!.AsObject();

        #region What it finds

        [Theory]
        [InlineData("bob.stone@example.test")]
        [InlineData("BOB.STONE@EXAMPLE.TEST")]
        [InlineData("  bob.stone@example.test  ")]
        public async Task Finds_a_user_by_exact_email_ignoring_case(string query)
        {
            var bob = await CreateUserAsync("bob.stone@example.test", "Bob", "Stone");

            (await FoundIdsAsync(query)).Should().Equal(bob.Id);
        }

        [Fact]
        public async Task Part_of_an_email_finds_nobody()
        {
            await CreateUserAsync("bob.stone@example.test", "Robert", "Stone");

            (await FoundIdsAsync("bob.stone@")).Should().BeEmpty();
        }

        [Theory]
        [InlineData("bo")]
        [InlineData("BOB")]
        [InlineData("sto")]
        [InlineData("bob st")]
        [InlineData("Bob Stone")]
        public async Task Finds_a_user_by_the_start_of_first_last_or_full_name(string query)
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");

            (await FoundIdsAsync(query)).Should().Equal(bob.Id);
        }

        [Theory]
        [InlineData("ob")]
        [InlineData("tone")]
        public async Task The_middle_of_a_name_finds_nobody(string query)
        {
            await CreateUserAsync("bob@example.test", "Bob", "Stone");

            (await FoundIdsAsync(query)).Should().BeEmpty();
        }

        [Theory]
        [InlineData("%%")]
        [InlineData("__")]
        [InlineData("b%")]
        [InlineData("b_b")]
        public async Task Like_wildcards_in_the_query_are_plain_characters(string query)
        {
            await CreateUserAsync("bob@example.test", "Bob", "Stone");

            (await FoundIdsAsync(query)).Should().BeEmpty();
        }

        [Fact]
        public async Task A_name_with_a_wildcard_character_is_found_by_it()
        {
            var odd = await CreateUserAsync("odd@example.test", "B%b", "Stone");
            await CreateUserAsync("bob@example.test", "Bob", "Stone");

            (await FoundIdsAsync("b%")).Should().Equal(odd.Id);
        }

        #endregion

        #region Who is never returned

        [Fact]
        public async Task The_caller_is_never_returned()
        {
            (await FoundIdsAsync("ann")).Should().BeEmpty();
            (await FoundIdsAsync(_me.Email!)).Should().BeEmpty();
        }

        [Fact]
        public async Task Unconfirmed_users_are_not_returned()
        {
            await CreateUserAsync("bob@example.test", "Bob", "Stone", confirmed: false);

            (await FoundIdsAsync("bob")).Should().BeEmpty();
            (await FoundIdsAsync("bob@example.test")).Should().BeEmpty();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Blocked_users_are_not_returned_in_either_direction(bool blockedByOther)
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            if (blockedByOther)
            {
                await InsertAsync(bob, _me, FriendshipStatus.Blocked);
            }
            else
            {
                await InsertAsync(_me, bob, FriendshipStatus.Blocked);
            }

            (await FoundIdsAsync("bob")).Should().BeEmpty();
        }

        [Fact]
        public async Task A_result_has_no_email_and_no_birthday()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");

            var result = await FoundAsync(bob);

            result.Select(p => p.Key).Should().BeEquivalentTo("id", "firstName", "lastName", "relationship", "requestId");
            result["firstName"]!.GetValue<string>().Should().Be("Bob");
            result["lastName"]!.GetValue<string>().Should().Be("Stone");
        }

        #endregion

        #region Relationship

        [Fact]
        public async Task A_stranger_has_no_relationship()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");

            var result = await FoundAsync(bob);

            result["relationship"]!.GetValue<string>().Should().Be("None");
            result["requestId"].Should().BeNull();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_friend_is_shown_as_friends_from_either_direction(bool bobAsked)
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            if (bobAsked)
            {
                await InsertAsync(bob, _me, FriendshipStatus.Accepted);
            }
            else
            {
                await InsertAsync(_me, bob, FriendshipStatus.Accepted);
            }

            var result = await FoundAsync(bob);

            result["relationship"]!.GetValue<string>().Should().Be("Friends");
            result["requestId"].Should().BeNull();
        }

        [Fact]
        public async Task A_request_i_sent_is_shown_with_its_id()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            var request = await InsertAsync(_me, bob, FriendshipStatus.Pending);

            var result = await FoundAsync(bob);

            result["relationship"]!.GetValue<string>().Should().Be("RequestSent");
            result["requestId"]!.GetValue<int>().Should().Be(request.Id);
        }

        [Fact]
        public async Task A_request_i_received_is_shown_with_its_id()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            var request = await InsertAsync(bob, _me, FriendshipStatus.Pending);

            var result = await FoundAsync(bob);

            result["relationship"]!.GetValue<string>().Should().Be("RequestReceived");
            result["requestId"]!.GetValue<int>().Should().Be(request.Id);
        }

        [Fact]
        public async Task A_rejected_request_counts_as_no_relationship()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            await InsertAsync(_me, bob, FriendshipStatus.Rejected);

            (await FoundAsync(bob))["relationship"]!.GetValue<string>().Should().Be("None");
        }

        [Fact]
        public async Task Friendships_of_other_users_do_not_change_the_relationship()
        {
            var bob = await CreateUserAsync("bob@example.test", "Bob", "Stone");
            var carol = await CreateUserAsync("carol@example.test", "Carol", "King");
            await InsertAsync(bob, carol, FriendshipStatus.Accepted);

            (await FoundAsync(bob))["relationship"]!.GetValue<string>().Should().Be("None");
        }

        #endregion

        #region Paging and order

        [Fact]
        public async Task Results_are_sorted_by_first_name_then_last_name()
        {
            var bobZed = await CreateUserAsync("bz@example.test", "Bob", "Zed");
            var bobAdams = await CreateUserAsync("ba@example.test", "Bob", "Adams");
            var boa = await CreateUserAsync("boa@example.test", "Boa", "Stone");

            (await FoundIdsAsync("bo")).Should().Equal(boa.Id, bobAdams.Id, bobZed.Id);
        }

        [Fact]
        public async Task Pages_split_the_results_and_say_whether_more_exist()
        {
            var ids = new List<string>();
            foreach (var name in new[] { "Bob1", "Bob2", "Bob3" })
            {
                ids.Add((await CreateUserAsync($"{name}@example.test", name, "Stone")).Id);
            }

            var first = await SearchAsync("query=bob&page=1&pageSize=2");
            var second = await SearchAsync("query=bob&page=2&pageSize=2");

            first["items"]!.AsArray().Select(x => x!["id"]!.GetValue<string>()).Should().Equal(ids[0], ids[1]);
            first["page"]!.GetValue<int>().Should().Be(1);
            first["pageSize"]!.GetValue<int>().Should().Be(2);
            first["hasMore"]!.GetValue<bool>().Should().BeTrue();
            second["items"]!.AsArray().Select(x => x!["id"]!.GetValue<string>()).Should().Equal(ids[2]);
            second["hasMore"]!.GetValue<bool>().Should().BeFalse();
        }

        [Fact]
        public async Task No_match_returns_200_with_an_empty_page()
        {
            var page = await SearchAsync("query=nobody");

            page["items"]!.AsArray().Should().BeEmpty();
            page["hasMore"]!.GetValue<bool>().Should().BeFalse();
        }

        #endregion

        #region Validation

        [Theory]
        [InlineData("")]
        [InlineData("query=")]
        [InlineData("query=a")]
        [InlineData("query=ann&page=0")]
        [InlineData("query=ann&pageSize=51")]
        public async Task Invalid_query_returns_400(string queryString)
        {
            var response = await _client.GetAsync($"/api/users?{queryString}");

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        #endregion
    }
}
