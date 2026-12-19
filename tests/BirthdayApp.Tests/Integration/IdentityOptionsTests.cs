using AwesomeAssertions;
using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Identity settings of the running app: one account per email, lockout ready for login hardening.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class IdentityOptionsTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public IdentityOptionsTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private IdentityOptions Options => _factory.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        [Fact]
        public void Email_must_be_unique()
        {
            Options.User.RequireUniqueEmail.Should().BeTrue();
        }

        [Fact]
        public void Lockout_after_five_failures_for_fifteen_minutes_also_for_new_users()
        {
            Options.Lockout.MaxFailedAccessAttempts.Should().Be(5);
            Options.Lockout.DefaultLockoutTimeSpan.Should().Be(TimeSpan.FromMinutes(15));
            Options.Lockout.AllowedForNewUsers.Should().BeTrue();
        }

        // Switched on in B-EmailCode, together with the confirmation step; until then sign-up must stay usable.
        [Fact]
        public void Confirmed_email_is_not_required_yet()
        {
            Options.SignIn.RequireConfirmedEmail.Should().BeFalse();
        }

        [Fact]
        public async Task A_second_account_with_the_same_email_but_another_user_name_is_rejected()
        {
            await _factory.CreateUserAsync("taken@example.test");
            using var scope = _factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var result = await userManager.CreateAsync(new ApplicationUser
            {
                UserName = "google-user",
                Email = "taken@example.test",
                Name = "Other",
                BirthDate = new DateOnly(1990, 1, 1)
            }, "Test!Pass123");

            result.Errors.Select(e => e.Code).Should().Contain(nameof(IdentityErrorDescriber.DuplicateEmail));
        }
    }
}
