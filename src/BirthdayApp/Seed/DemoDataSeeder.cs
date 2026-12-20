using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Seed
{
    /// <summary>
    /// Demo data for local development, run with <c>dotnet run --project src/BirthdayApp -- seed</c>.
    /// Five confirmed users, all with the password <see cref="Password"/> (development only, not a secret):
    /// <list type="bullet">
    /// <item>alice@demo.local: friends with Bob and Carol; a request from Dan (incoming) and to Eve (outgoing).
    /// Carol booked one of her wishes; she booked Bob's running shoes, which Bob edited afterwards.</item>
    /// <item>bob@demo.local: birthday in 3 days. carol@demo.local: birthday in 20 days. Bob and Carol are friends too.</item>
    /// <item>dan@demo.local, eve@demo.local: Eve has no birthday, so her profile is incomplete.</item>
    /// </list>
    /// Birthdays are relative to today, so the birthdays list is never empty.
    /// </summary>
    public static class DemoDataSeeder
    {
        public const string Password = "Demo!Pass123";
        public const string AliceEmail = "alice@demo.local";

        /// <summary>Adds the demo data; returns false (and changes nothing) when it is already there.</summary>
        public static async Task<bool> SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
        {
            // Checked before anything else, so a wrong environment never touches its database.
            if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
            {
                throw new InvalidOperationException("Demo data can only be seeded in the Development environment.");
            }

            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

            await db.Database.MigrateAsync(cancellationToken);
            if (await userManager.FindByEmailAsync(AliceEmail) is not null)
            {
                return false;
            }

            var now = clock.GetUtcNow().UtcDateTime;
            var today = DateOnly.FromDateTime(now);

            // One transaction: UserManager saves through the same scoped DbContext, so a failure leaves nothing behind.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var alice = await CreateUserAsync(userManager, AliceEmail, "Alice", "Johnson", BornForBirthdayIn(today, 60, 28));
            var bob = await CreateUserAsync(userManager, "bob@demo.local", "Bob", "Miller", BornForBirthdayIn(today, 3, 28));
            var carol = await CreateUserAsync(userManager, "carol@demo.local", "Carol", "Davis", BornForBirthdayIn(today, 20, 32));
            var dan = await CreateUserAsync(userManager, "dan@demo.local", "Dan", "Wilson", BornForBirthdayIn(today, 75, 24));
            var eve = await CreateUserAsync(userManager, "eve@demo.local", "Eve", "Taylor", birthDate: null);

            db.Friendships.AddRange(
                Friendship(alice, bob, FriendshipStatus.Accepted, now.AddDays(-30)),
                Friendship(carol, alice, FriendshipStatus.Accepted, now.AddDays(-20)),
                Friendship(bob, carol, FriendshipStatus.Accepted, now.AddDays(-10)),
                Friendship(dan, alice, FriendshipStatus.Pending, now.AddDays(-1)),
                Friendship(alice, eve, FriendshipStatus.Pending, now.AddHours(-2)));

            // New rows, so the booking fields are simply part of the insert (no load-check-save).
            db.WishItems.AddRange(
                Wish(alice, "Noise-cancelling headphones", "Over-ear, black or grey.", bookedBy: carol, bookedAt: now.AddDays(-3)),
                Wish(alice, "Italian cookbook", "Something with lots of pasta recipes."),
                Wish(alice, "Board game night", "Any two-player strategy game.", "https://boardgamegeek.com"),
                Wish(bob, "Running shoes", "Size 44, for road running. Blue if possible.",
                    bookedBy: alice, bookedAt: now.AddDays(-5), updatedAt: now.AddDays(-2)),
                Wish(bob, "Coffee grinder", "A manual burr grinder."),
                Wish(carol, "Concert tickets", "Two tickets for any jazz concert.", bookedBy: bob, bookedAt: now.AddDays(-1)),
                Wish(carol, "Plant pot", "Large, terracotta."),
                Wish(dan, "Camping lantern", "Rechargeable."));

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        // Born `age` years before the birthday that comes in `days` days. Ages are multiples of 4,
        // so the birth year has the same leap-year status and 29 February stays a real date.
        private static DateOnly BornForBirthdayIn(DateOnly today, int days, int age)
        {
            var next = today.AddDays(days);
            return new DateOnly(next.Year - age, next.Month, next.Day);
        }

        private static async Task<ApplicationUser> CreateUserAsync(UserManager<ApplicationUser> userManager,
            string email, string firstName, string lastName, DateOnly? birthDate)
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                BirthDate = birthDate
            };

            var result = await userManager.CreateAsync(user, Password);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Could not create demo user '{email}': {errors}");
            }

            return user;
        }

        private static Friendship Friendship(ApplicationUser requester, ApplicationUser receiver,
            FriendshipStatus status, DateTime createdAt) => new()
        {
            RequesterId = requester.Id,
            ReceiverId = receiver.Id,
            Status = status,
            CreatedAt = createdAt
        };

        private static WishItem Wish(ApplicationUser owner, string title, string description, string? link = null,
            ApplicationUser? bookedBy = null, DateTime? bookedAt = null, DateTime? updatedAt = null) => new()
        {
            OwnerId = owner.Id,
            Title = title,
            Description = description,
            Link = link,
            IsBooked = bookedBy is not null,
            BookedByUser = bookedBy?.Id,
            BookedAt = bookedAt,
            UpdatedAt = updatedAt
        };
    }
}
