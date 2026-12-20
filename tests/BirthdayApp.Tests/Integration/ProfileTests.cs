using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// GET /api/auth/me shows the caller's profile and whether it is complete;
    /// PUT /api/users/me/profile sets the names and the birthday.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class ProfileTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public ProfileTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        // Like a Google user: names known, no birthday yet.
        private async Task<ApplicationUser> CreateUserWithoutBirthdayAsync(string email = "new@example.test")
        {
            using var scope = _factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FirstName = "Ann", LastName = "Lee", EmailConfirmed = true };
            (await users.CreateAsync(user)).Succeeded.Should().BeTrue();
            return user;
        }

        private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
        }

        private static Task<HttpResponseMessage> PutProfileAsync(HttpClient client, string firstName = "Ann",
            string lastName = "Lee", string birthDate = "1990-05-17") =>
            client.PutAsJsonAsync("/api/users/me/profile", new { firstName, lastName, birthDate });

        [Fact]
        public async Task Me_returns_the_callers_profile()
        {
            var user = await CreateUserWithoutBirthdayAsync();

            var me = await JsonAsync(await _factory.CreateClientFor(user).GetAsync("/api/auth/me"));

            me.GetProperty("id").GetString().Should().Be(user.Id);
            me.GetProperty("email").GetString().Should().Be("new@example.test");
            me.GetProperty("firstName").GetString().Should().Be("Ann");
            me.GetProperty("lastName").GetString().Should().Be("Lee");
            me.GetProperty("birthDate").ValueKind.Should().Be(JsonValueKind.Null);
            me.GetProperty("profileComplete").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Setting_the_profile_completes_it()
        {
            var client = _factory.CreateClientFor(await CreateUserWithoutBirthdayAsync());

            var updated = await JsonAsync(await PutProfileAsync(client, "Annie", "Leeson", "1990-05-17"));

            updated.GetProperty("firstName").GetString().Should().Be("Annie");
            updated.GetProperty("lastName").GetString().Should().Be("Leeson");
            updated.GetProperty("birthDate").GetString().Should().Be("1990-05-17");
            updated.GetProperty("profileComplete").GetBoolean().Should().BeTrue();

            var me = await JsonAsync(await client.GetAsync("/api/auth/me"));
            me.GetProperty("birthDate").GetString().Should().Be("1990-05-17");
            me.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task The_profile_update_only_changes_the_caller()
        {
            var caller = await CreateUserWithoutBirthdayAsync("caller@example.test");
            var other = await CreateUserWithoutBirthdayAsync("other@example.test");

            await PutProfileAsync(_factory.CreateClientFor(caller), "Changed");

            var otherMe = await JsonAsync(await _factory.CreateClientFor(other).GetAsync("/api/auth/me"));
            otherMe.GetProperty("firstName").GetString().Should().Be("Ann");
            otherMe.GetProperty("birthDate").ValueKind.Should().Be(JsonValueKind.Null);
        }

        [Fact]
        public async Task A_birthday_in_the_future_returns_400_and_changes_nothing()
        {
            var client = _factory.CreateClientFor(await CreateUserWithoutBirthdayAsync());
            var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");

            var response = await PutProfileAsync(client, birthDate: tomorrow);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors");
            errors.TryGetProperty("BirthDate", out _).Should().BeTrue();
            (await JsonAsync(await client.GetAsync("/api/auth/me"))).GetProperty("birthDate").ValueKind
                .Should().Be(JsonValueKind.Null);
        }

        [Fact]
        public async Task An_empty_first_name_returns_400()
        {
            var client = _factory.CreateClientFor(await CreateUserWithoutBirthdayAsync());

            (await PutProfileAsync(client, firstName: "")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Me_for_a_deleted_user_returns_404()
        {
            var user = await CreateUserWithoutBirthdayAsync();
            var client = _factory.CreateClientFor(user);
            using (var scope = _factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                await users.DeleteAsync((await users.FindByIdAsync(user.Id))!);
            }

            (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await PutProfileAsync(client)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }
}
