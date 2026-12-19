using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using BirthdayApp.Services;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Sign-up with an emailed code: register → code → verify → JWT, plus resend,
    /// and none of the answers reveal whether an email has an account.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public partial class EmailCodeTests : IAsyncLifetime
    {
        private const string Email = "new@example.test";
        private const string Password = "Test!Pass123";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public EmailCodeTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [GeneratedRegex(@"\b\d{6}\b")]
        private static partial Regex SixDigits();

        private Task<HttpResponseMessage> RegisterAsync(string email = Email, string password = Password) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
                new { name = "New User", email, password, birthDate = "1990-01-01" });

        private Task<HttpResponseMessage> VerifyAsync(string code, string email = Email, string password = Password) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/verify", new { email, password, code });

        private Task<HttpResponseMessage> ResendAsync(string email = Email) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/resend", new { email });

        private Task<HttpResponseMessage> LoginAsync(string email = Email, string password = Password) =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

        private string LastCodeFor(string email = Email)
        {
            var match = SixDigits().Match(_factory.Emails.To(email).Last().Content.TextBody);
            match.Success.Should().BeTrue("the email should contain a 6-digit code");
            return match.Value;
        }

        private static string Wrong(string code) => ((int.Parse(code) + 1) % 1_000_000).ToString("D6");

        // Moves the user's codes into the past, as if time had passed.
        private async Task AgeCodesAsync(TimeSpan by)
        {
            await using var db = _database.CreateDbContext();
            await db.EmailVerificationCodes.ExecuteUpdateAsync(s => s
                .SetProperty(c => c.CreatedAt, c => c.CreatedAt - by)
                .SetProperty(c => c.ExpiresAt, c => c.ExpiresAt - by));
        }

        private Task PassResendCooldownAsync() => AgeCodesAsync(TimeSpan.FromSeconds(61));

        // The body without traceId, which differs for every request.
        private static async Task<string> RefusalBodyAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            body.Remove("traceId");
            return body.ToJsonString();
        }

        private static async Task<string> TokenAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
        }

        [Fact]
        public async Task Register_emails_a_six_digit_code()
        {
            (await RegisterAsync()).StatusCode.Should().Be(HttpStatusCode.NoContent);

            var email = _factory.Emails.To(Email).Should().ContainSingle().Which;
            email.ToName.Should().Be("New User");
            SixDigits().IsMatch(email.Content.TextBody).Should().BeTrue();
            SixDigits().IsMatch(email.Content.HtmlBody).Should().BeTrue();
        }

        [Fact]
        public async Task An_unconfirmed_user_cannot_log_in_and_gets_the_usual_401()
        {
            await RegisterAsync();

            var response = await LoginAsync();

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await response.Content.ReadAsStringAsync()).Should().Contain(AuthService.InvalidCredentials);
        }

        [Fact]
        public async Task Verifying_the_emailed_code_returns_a_token_the_api_accepts_and_allows_login()
        {
            await RegisterAsync();

            var token = await TokenAsync(await VerifyAsync(LastCodeFor()));

            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var me = JsonNode.Parse(await client.GetStringAsync("/api/auth/me"))!;
            me["email"]!.GetValue<string>().Should().Be(Email);
            (await LoginAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task A_code_works_only_once()
        {
            await RegisterAsync();
            var code = LastCodeFor();
            await TokenAsync(await VerifyAsync(code));

            (await VerifyAsync(code)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Five_wrong_tries_make_the_code_invalid_even_for_the_right_code()
        {
            await RegisterAsync();
            var code = LastCodeFor();
            for (var i = 0; i < VerificationCodeService.MaxAttempts; i++)
            {
                (await VerifyAsync(Wrong(code))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            (await VerifyAsync(code)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Four_wrong_tries_still_leave_the_right_code_usable()
        {
            await RegisterAsync();
            var code = LastCodeFor();
            for (var i = 0; i < VerificationCodeService.MaxAttempts - 1; i++)
            {
                await VerifyAsync(Wrong(code));
            }

            await TokenAsync(await VerifyAsync(code));
        }

        [Fact]
        public async Task An_expired_code_is_refused()
        {
            await RegisterAsync();
            var code = LastCodeFor();

            await AgeCodesAsync(VerificationCodeService.Lifetime + TimeSpan.FromSeconds(1));

            (await VerifyAsync(code)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Every_refusal_looks_the_same()
        {
            await _factory.CreateUserAsync("confirmed@example.test");
            await RegisterAsync();
            var code = LastCodeFor();

            var wrong = await RefusalBodyAsync(await VerifyAsync(Wrong(code)));
            var wrongPassword = await RefusalBodyAsync(await VerifyAsync(code, password: "Other!Pass456"));
            var unknown = await RefusalBodyAsync(await VerifyAsync(code, "nobody@example.test"));
            var confirmed = await RefusalBodyAsync(await VerifyAsync(code, "confirmed@example.test"));

            wrongPassword.Should().Be(wrong);
            unknown.Should().Be(wrong);
            confirmed.Should().Be(wrong);
        }

        [Fact]
        public async Task Resend_emails_a_new_code_and_the_old_one_stops_working()
        {
            await RegisterAsync();
            var oldCode = LastCodeFor();
            await PassResendCooldownAsync();

            (await ResendAsync()).StatusCode.Should().Be(HttpStatusCode.NoContent);

            _factory.Emails.To(Email).Should().HaveCount(2);
            var newCode = LastCodeFor();
            if (newCode != oldCode)
            {
                (await VerifyAsync(oldCode)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }
            await TokenAsync(await VerifyAsync(newCode));
        }

        [Fact]
        public async Task Resend_during_the_cooldown_sends_nothing()
        {
            await RegisterAsync();

            (await ResendAsync()).StatusCode.Should().Be(HttpStatusCode.NoContent);

            _factory.Emails.To(Email).Should().ContainSingle();
        }

        [Fact]
        public async Task Resend_for_an_unknown_or_confirmed_email_answers_204_and_sends_nothing()
        {
            await _factory.CreateUserAsync("confirmed@example.test");

            (await ResendAsync("nobody@example.test")).StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await ResendAsync("confirmed@example.test")).StatusCode.Should().Be(HttpStatusCode.NoContent);

            _factory.Emails.All.Should().BeEmpty();
        }

        [Fact]
        public async Task Registering_a_taken_confirmed_email_tells_the_owner_they_already_have_an_account()
        {
            await _factory.CreateUserAsync("taken@example.test", "Owner");

            (await RegisterAsync("taken@example.test")).StatusCode.Should().Be(HttpStatusCode.NoContent);

            var email = _factory.Emails.To("taken@example.test").Should().ContainSingle().Which;
            email.ToName.Should().Be("Owner");
            email.Content.Subject.Should().Contain("already have an account");
            SixDigits().IsMatch(email.Content.TextBody).Should().BeFalse();
        }

        [Fact]
        public async Task Someone_who_registered_the_email_first_cannot_take_over_the_account()
        {
            await RegisterAsync(password: "Attacker!Pass1");
            await PassResendCooldownAsync();

            (await RegisterAsync()).StatusCode.Should().Be(HttpStatusCode.NoContent);

            _factory.Emails.To(Email).Should().HaveCount(2);
            await TokenAsync(await VerifyAsync(LastCodeFor()));
            (await LoginAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
            (await LoginAsync(password: "Attacker!Pass1")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task The_right_code_with_a_password_that_is_not_the_accounts_is_refused()
        {
            await RegisterAsync();

            (await VerifyAsync(LastCodeFor(), password: "Other!Pass456")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Wrong_codes_count_across_resends_and_lock_the_user()
        {
            await RegisterAsync();
            var first = LastCodeFor();
            for (var i = 0; i < 3; i++)
            {
                await VerifyAsync(Wrong(first));
            }
            await PassResendCooldownAsync();
            await ResendAsync();
            var second = LastCodeFor();
            for (var i = 0; i < 2; i++)
            {
                await VerifyAsync(Wrong(second));
            }

            (await VerifyAsync(second)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task A_code_that_is_not_six_digits_is_a_validation_error()
        {
            var response = await VerifyAsync("12ab");

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!["Code"].Should().NotBeNull();
        }
    }
}
