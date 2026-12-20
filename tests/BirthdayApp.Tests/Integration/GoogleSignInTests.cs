using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// POST /api/auth/google: a valid Google ID token finds the linked user, links an existing user with the
    /// same verified email, or creates a new one, and always returns the same JWT as a normal login.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class GoogleSignInTests : IAsyncLifetime
    {
        private const string Email = "user@example.test";
        private const string Password = "Test!Pass123";
        private const string GoogleId = "google-account-1";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public GoogleSignInTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private string GoogleToken(string email = Email, bool emailVerified = true, string subject = GoogleId) =>
            _factory.Google.Issue(new GoogleUser(subject, email, emailVerified, "Ann", "Lee"));

        private Task<HttpResponseMessage> SignInAsync(string idToken) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/google", new { idToken });

        private Task<HttpResponseMessage> PasswordLoginAsync() =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });

        // The email the returned JWT belongs to, read back through /me.
        private async Task<string> SignedInEmailAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
            return me.GetProperty("email").GetString()!;
        }

        private async Task<T> WithUserManagerAsync<T>(Func<UserManager<ApplicationUser>, Task<T>> action)
        {
            using var scope = _factory.Services.CreateScope();
            return await action(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
        }

        private Task<ApplicationUser?> FindUserAsync(string email = Email) =>
            WithUserManagerAsync(users => users.FindByEmailAsync(email));

        private Task<ApplicationUser?> FindByGoogleIdAsync() =>
            WithUserManagerAsync(users => users.FindByLoginAsync("Google", GoogleId));

        [Fact]
        public async Task A_new_google_user_gets_a_confirmed_account_without_password_or_birthday()
        {
            (await SignedInEmailAsync(await SignInAsync(GoogleToken()))).Should().Be(Email);

            var user = (await FindUserAsync())!;
            user.EmailConfirmed.Should().BeTrue();
            user.PasswordHash.Should().BeNull();
            user.BirthDate.Should().BeNull();
            user.FirstName.Should().Be("Ann");
            user.LastName.Should().Be("Lee");
            (await FindByGoogleIdAsync())!.Id.Should().Be(user.Id);
        }

        // Some Google accounts have no given or family name. The email is NOT used as a name (friends would see it);
        // the names stay empty and the profile is incomplete until the user fills them in.
        [Fact]
        public async Task A_google_account_without_names_gets_empty_names_not_the_email()
        {
            var token = _factory.Google.Issue(new GoogleUser(GoogleId, Email, true, null, null));

            (await SignInAsync(token)).StatusCode.Should().Be(HttpStatusCode.OK);

            var user = (await FindUserAsync())!;
            user.FirstName.Should().BeEmpty();
            user.LastName.Should().BeEmpty();
            user.ProfileComplete.Should().BeFalse();
        }

        [Fact]
        public async Task Signing_in_again_uses_the_same_account()
        {
            await SignInAsync(GoogleToken());
            var first = (await FindUserAsync())!;

            (await SignedInEmailAsync(await SignInAsync(GoogleToken()))).Should().Be(Email);

            var logins = await WithUserManagerAsync(users => users.GetLoginsAsync(first));
            logins.Should().ContainSingle();
            (await FindByGoogleIdAsync())!.Id.Should().Be(first.Id);
        }

        [Fact]
        public async Task A_linked_account_is_found_by_its_google_id_even_when_the_google_email_changes()
        {
            await SignInAsync(GoogleToken());

            (await SignedInEmailAsync(await SignInAsync(GoogleToken(email: "renamed@example.test")))).Should().Be(Email);
            (await FindUserAsync("renamed@example.test")).Should().BeNull();
        }

        [Fact]
        public async Task An_existing_confirmed_user_is_linked_and_keeps_their_password()
        {
            var existing = await _factory.CreateUserAsync(Email);

            (await SignedInEmailAsync(await SignInAsync(GoogleToken()))).Should().Be(Email);

            (await FindByGoogleIdAsync())!.Id.Should().Be(existing.Id);
            (await PasswordLoginAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task An_unconfirmed_account_with_the_same_email_is_confirmed_and_loses_its_unproven_password()
        {
            // Someone registered this email with their own password but never proved they own it.
            await WithUserManagerAsync(users => users.CreateAsync(new ApplicationUser
            {
                UserName = Email,
                Email = Email,
                FirstName = "Someone",
                BirthDate = new DateOnly(1990, 1, 1)
            }, Password));

            (await SignedInEmailAsync(await SignInAsync(GoogleToken()))).Should().Be(Email);

            var user = (await FindUserAsync())!;
            user.EmailConfirmed.Should().BeTrue();
            (await WithUserManagerAsync(users => users.HasPasswordAsync(user))).Should().BeFalse();
            (await PasswordLoginAsync()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task An_invalid_token_gets_401_problem_details()
        {
            var response = await SignInAsync("not-a-google-token");

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        }

        [Fact]
        public async Task An_email_google_has_not_verified_gets_401_and_creates_no_account()
        {
            (await SignInAsync(GoogleToken(emailVerified: false))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            (await FindUserAsync()).Should().BeNull();
        }

        [Fact]
        public async Task An_email_google_has_not_verified_is_never_linked_to_an_existing_account()
        {
            await _factory.CreateUserAsync(Email);

            (await SignInAsync(GoogleToken(emailVerified: false))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            (await FindByGoogleIdAsync()).Should().BeNull();
        }

        [Fact]
        public async Task A_locked_out_user_gets_401()
        {
            var user = await _factory.CreateUserAsync(Email);
            await WithUserManagerAsync(async users =>
                await users.SetLockoutEndDateAsync((await users.FindByIdAsync(user.Id))!, DateTimeOffset.UtcNow.AddMinutes(15)));

            (await SignInAsync(GoogleToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task A_refused_locked_out_account_is_left_unchanged()
        {
            await WithUserManagerAsync(async users =>
            {
                var unconfirmed = new ApplicationUser { UserName = Email, Email = Email, FirstName = "Someone" };
                await users.CreateAsync(unconfirmed, Password);
                return await users.SetLockoutEndDateAsync(unconfirmed, DateTimeOffset.UtcNow.AddMinutes(15));
            });

            (await SignInAsync(GoogleToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            var user = (await FindUserAsync())!;
            user.EmailConfirmed.Should().BeFalse();
            (await WithUserManagerAsync(users => users.HasPasswordAsync(user))).Should().BeTrue();
            (await FindByGoogleIdAsync()).Should().BeNull();
        }

        [Fact]
        public async Task An_empty_token_gets_400()
        {
            (await SignInAsync("")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }
}
