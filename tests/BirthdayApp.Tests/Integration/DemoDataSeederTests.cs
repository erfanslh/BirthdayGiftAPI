using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BirthdayApp.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// `dotnet run --project src/BirthdayApp -- seed` fills a development database with demo users,
    /// friendships, wishes and bookings, so every screen has data. The checks go through the real API.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class DemoDataSeederTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public DemoDataSeederTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<HttpClient> LoginAsync(string email)
        {
            var client = _factory.CreateClient();
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = DemoDataSeeder.Password });
            response.StatusCode.Should().Be(HttpStatusCode.OK, because: $"{email} logs in with the demo password");

            var token = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        private static async Task<JsonNode> GetAsync(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, because: url);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        }

        private static string[] FirstNames(JsonNode list, string? path = null) =>
            list.AsArray().Select(x => (path is null ? x : x![path])!["firstName"]!.GetValue<string>()).ToArray();

        private async Task<(int Users, int Friendships, int Wishes)> CountRowsAsync()
        {
            await using var db = _database.CreateDbContext();
            return (await db.Users.CountAsync(), await db.Friendships.CountAsync(), await db.WishItems.IgnoreQueryFilters().CountAsync());
        }

        [Fact]
        public async Task Creates_five_confirmed_demo_users()
        {
            var seeded = await DemoDataSeeder.SeedAsync(_factory.Services);

            seeded.Should().BeTrue();
            await using var db = _database.CreateDbContext();
            var users = await db.Users.OrderBy(u => u.FirstName).ToListAsync();
            users.Select(u => u.Email).Should().Equal(
                "alice@demo.local", "bob@demo.local", "carol@demo.local", "dan@demo.local", "eve@demo.local");
            users.Should().OnlyContain(u => u.EmailConfirmed);
        }

        [Fact]
        public async Task A_second_run_changes_nothing()
        {
            await DemoDataSeeder.SeedAsync(_factory.Services);
            var before = await CountRowsAsync();

            var seededAgain = await DemoDataSeeder.SeedAsync(_factory.Services);

            seededAgain.Should().BeFalse();
            (await CountRowsAsync()).Should().Be(before);
        }

        [Fact]
        public async Task Refuses_outside_development_before_touching_the_database()
        {
            var environment = Substitute.For<IHostEnvironment>();
            environment.EnvironmentName.Returns(Environments.Production);
            var services = new ServiceCollection().AddSingleton(environment).BuildServiceProvider();

            var seed = () => DemoDataSeeder.SeedAsync(services);

            await seed.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Development*");
            (await CountRowsAsync()).Should().Be((0, 0, 0));
        }

        [Fact]
        public async Task Alice_has_friends_requests_and_upcoming_birthdays()
        {
            await DemoDataSeeder.SeedAsync(_factory.Services);
            var alice = await LoginAsync(DemoDataSeeder.AliceEmail);

            FirstNames(await GetAsync(alice, "/api/friends")).Should().Equal("Bob", "Carol");

            var requests = await GetAsync(alice, "/api/friends/requests");
            FirstNames(requests["incoming"]!).Should().Equal("Dan");
            FirstNames(requests["outgoing"]!).Should().Equal("Eve");

            var birthdays = await GetAsync(alice, "/api/friends/birthdays?days=30");
            FirstNames(birthdays).Should().Equal("Bob", "Carol");
            birthdays[0]!["daysUntil"]!.GetValue<int>().Should().Be(3);
        }

        [Fact]
        public async Task Alice_booked_a_wish_that_was_edited_after_she_booked_it()
        {
            await DemoDataSeeder.SeedAsync(_factory.Services);
            var alice = await LoginAsync(DemoDataSeeder.AliceEmail);

            var bookings = (await GetAsync(alice, "/api/bookings")).AsArray();

            bookings.Should().ContainSingle();
            bookings[0]!["ownerName"]!.GetValue<string>().Should().Be("Bob Miller");
            bookings[0]!["updatedAfterYouBooked"]!.GetValue<bool>().Should().BeTrue();
        }

        [Fact]
        public async Task A_wish_of_alice_is_booked_by_someone_else()
        {
            await DemoDataSeeder.SeedAsync(_factory.Services);
            var alice = await LoginAsync(DemoDataSeeder.AliceEmail);
            var bob = await LoginAsync("bob@demo.local");
            var aliceId = (await GetAsync(alice, "/api/auth/me"))["id"]!.GetValue<string>();

            var wishes = (await GetAsync(bob, $"/api/friends/{aliceId}/wishes")).AsArray();

            wishes.Should().HaveCount(3);
            wishes.Should().ContainSingle(w => w!["isBooked"]!.GetValue<bool>() && !w["bookedByMe"]!.GetValue<bool>());
        }

        [Fact]
        public async Task Eve_has_no_birthday_so_her_profile_is_incomplete()
        {
            await DemoDataSeeder.SeedAsync(_factory.Services);
            var eve = await LoginAsync("eve@demo.local");

            (await GetAsync(eve, "/api/auth/me"))["profileComplete"]!.GetValue<bool>().Should().BeFalse();
        }
    }
}
