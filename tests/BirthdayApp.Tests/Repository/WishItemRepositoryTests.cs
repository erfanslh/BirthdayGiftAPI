using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Tests.Integration;

namespace BirthdayApp.Tests.Repository
{
    [Collection(DatabaseCollection.Name)]
    public class WishItemRepositoryTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private ApplicationUser _owner = null!;
        private ApplicationUser _booker = null!;
        private ApplicationUser _other = null!;

        public WishItemRepositoryTests(PostgresFixture database)
        {
            _database = database;
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            await using var db = _database.CreateDbContext();
            _owner = CreateUser("owner@example.test", "Owner");
            _booker = CreateUser("booker@example.test", "Booker");
            _other = CreateUser("other@example.test", "Other");
            db.Users.AddRange(_owner, _booker, _other);
            db.WishItems.AddRange(
                new WishItem { Title = "Mine", OwnerId = _owner.Id, IsBooked = true, BookedByUser = _booker.Id },
                new WishItem { Title = "Theirs", OwnerId = _owner.Id, IsBooked = true, BookedByUser = _other.Id },
                new WishItem { Title = "Free", OwnerId = _owner.Id });
            await db.SaveChangesAsync();
        }

        public Task DisposeAsync() => Task.CompletedTask;

        private static ApplicationUser CreateUser(string email, string name) => new()
        {
            UserName = email,
            Email = email,
            Name = name,
            BirthDate = new DateOnly(1990, 1, 1)
        };

        [Fact]
        public async Task GetBookedByUserAsync_returns_only_the_users_bookings_with_the_owner_loaded()
        {
            await using var db = _database.CreateDbContext();

            var result = (await new WishItemRepository(db).GetBookedByUserAsync(_booker.Id)).ToList();

            result.Should().ContainSingle().Which.Title.Should().Be("Mine");
            result[0].Owner!.Name.Should().Be("Owner");
        }

        [Fact]
        public async Task GetBookedByUserAsync_returns_an_empty_list_when_nothing_is_booked()
        {
            await using var db = _database.CreateDbContext();

            (await new WishItemRepository(db).GetBookedByUserAsync(_owner.Id)).Should().BeEmpty();
        }
    }
}
