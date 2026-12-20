using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Tests.Integration;
using Microsoft.EntityFrameworkCore;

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
            FirstName = name,
            BirthDate = new DateOnly(1990, 1, 1)
        };

        [Fact]
        public async Task GetBookedByUserAsync_returns_only_the_users_bookings_with_the_owner_loaded()
        {
            await using var db = _database.CreateDbContext();

            var result = (await new WishItemRepository(db).GetBookedByUserAsync(_booker.Id)).ToList();

            result.Should().ContainSingle().Which.Title.Should().Be("Mine");
            result[0].Owner!.FirstName.Should().Be("Owner");
        }

        [Fact]
        public async Task GetBookedByUserAsync_includes_wishes_the_owner_deleted()
        {
            await SoftDeleteAsync("Mine");
            await using var db = _database.CreateDbContext();

            var result = await new WishItemRepository(db).GetBookedByUserAsync(_booker.Id);

            result.Should().ContainSingle().Which.DeletedAt.Should().NotBeNull();
        }

        [Fact]
        public async Task Remove_only_marks_the_wish_deleted_after_save()
        {
            await using (var db = _database.CreateDbContext())
            {
                var repository = new WishItemRepository(db);
                var wish = await db.WishItems.SingleAsync(w => w.Title == "Mine");
                await repository.Remove(wish);
                await repository.SaveChangesAsync();
            }

            await using var check = _database.CreateDbContext();
            var stored = await check.WishItems.IgnoreQueryFilters().SingleAsync(w => w.Title == "Mine");
            stored.DeletedAt.Should().NotBeNull();
            stored.IsBooked.Should().BeTrue();
            stored.BookedByUser.Should().Be(_booker.Id);
        }

        [Fact]
        public async Task Deleted_wishes_are_hidden_from_the_owners_list_and_get_by_id()
        {
            var id = await SoftDeleteAsync("Free");
            await using var db = _database.CreateDbContext();
            var repository = new WishItemRepository(db);

            (await repository.GetUserWishListAsync(_owner.Id)).Select(w => w.Title).Should().BeEquivalentTo("Mine", "Theirs");
            (await repository.GetByIdAsync(id)).Should().BeNull();
        }

        [Fact]
        public async Task TryBookAsync_does_not_book_a_deleted_wish()
        {
            var id = await SoftDeleteAsync("Free");
            await using var db = _database.CreateDbContext();

            (await new WishItemRepository(db).TryBookAsync(id, _booker.Id)).Should().BeFalse();
        }

        [Fact]
        public async Task ReleaseBookingsBetweenAsync_releases_both_directions_and_nothing_else()
        {
            await using (var setup = _database.CreateDbContext())
            {
                setup.WishItems.AddRange(
                    new WishItem { Title = "BookersWish", OwnerId = _booker.Id, IsBooked = true, BookedByUser = _owner.Id },
                    new WishItem { Title = "Deleted", OwnerId = _owner.Id, IsBooked = true, BookedByUser = _booker.Id, DeletedAt = DateTime.UtcNow });
                await setup.SaveChangesAsync();
            }

            await using (var db = _database.CreateDbContext())
            {
                await new WishItemRepository(db).ReleaseBookingsBetweenAsync(_owner.Id, _booker.Id);
            }

            await using var check = _database.CreateDbContext();
            var wishes = await check.WishItems.IgnoreQueryFilters().ToDictionaryAsync(w => w.Title, w => w.BookedByUser);
            wishes["Mine"].Should().BeNull();
            wishes["BookersWish"].Should().BeNull();
            wishes["Deleted"].Should().BeNull();
            wishes["Theirs"].Should().Be(_other.Id);
            (await check.WishItems.IgnoreQueryFilters().CountAsync(w => w.IsBooked && w.BookedByUser == null)).Should().Be(0);
        }

        [Fact]
        public async Task ReleaseBookingsBetweenAsync_is_undone_when_the_transaction_is_not_committed()
        {
            await using (var db = _database.CreateDbContext())
            {
                await using var transaction = await new FriendshipRepository(db).BeginTransactionAsync();
                await new WishItemRepository(db).ReleaseBookingsBetweenAsync(_owner.Id, _booker.Id);
            }

            await using var check = _database.CreateDbContext();
            (await check.WishItems.SingleAsync(w => w.Title == "Mine")).BookedByUser.Should().Be(_booker.Id);
        }

        [Fact]
        public async Task TryBookAsync_records_when_the_wish_was_booked_and_TryUnbookAsync_clears_it()
        {
            int id;
            await using (var db = _database.CreateDbContext())
            {
                id = (await db.WishItems.SingleAsync(w => w.Title == "Free")).Id;
                (await new WishItemRepository(db).TryBookAsync(id, _booker.Id)).Should().BeTrue();
            }
            (await BookedAtAsync(id)).Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));

            await using (var db = _database.CreateDbContext())
            {
                (await new WishItemRepository(db).TryUnbookAsync(id, _booker.Id)).Should().BeTrue();
            }
            (await BookedAtAsync(id)).Should().BeNull();
        }

        [Fact]
        public async Task ReleaseBookingsBetweenAsync_clears_when_the_wish_was_booked()
        {
            await using (var setup = _database.CreateDbContext())
            {
                var wish = await setup.WishItems.SingleAsync(w => w.Title == "Mine");
                wish.BookedAt = DateTime.UtcNow;
                await setup.SaveChangesAsync();
            }

            await using (var db = _database.CreateDbContext())
            {
                await new WishItemRepository(db).ReleaseBookingsBetweenAsync(_owner.Id, _booker.Id);
            }

            await using var check = _database.CreateDbContext();
            (await check.WishItems.SingleAsync(w => w.Title == "Mine")).BookedAt.Should().BeNull();
        }

        private async Task<DateTime?> BookedAtAsync(int id)
        {
            await using var db = _database.CreateDbContext();
            return (await db.WishItems.SingleAsync(w => w.Id == id)).BookedAt;
        }

        private async Task<int> SoftDeleteAsync(string title)
        {
            await using var db = _database.CreateDbContext();
            var wish = await db.WishItems.SingleAsync(w => w.Title == title);
            wish.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return wish.Id;
        }

        [Fact]
        public async Task GetBookedByUserAsync_returns_an_empty_list_when_nothing_is_booked()
        {
            await using var db = _database.CreateDbContext();

            (await new WishItemRepository(db).GetBookedByUserAsync(_owner.Id)).Should().BeEmpty();
        }
    }
}
