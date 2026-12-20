using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using BirthdayApp.Tests.Integration;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;

namespace BirthdayApp.Tests.Repository
{
    /// <summary>
    /// Two requests running at the same time each have their own DbContext. Loading the wish into
    /// every context first freezes the state each request "saw" when it read the row, so the race
    /// is reproduced deterministically: the later write must not be based on what it read earlier.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class BookingConcurrencyTests : IAsyncLifetime
    {
        private static readonly IMapper Mapper =
            new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper();

        private readonly PostgresFixture _database;
        private readonly List<ApplicationDbContext> _contexts = [];
        private ApplicationUser _owner = null!;
        private ApplicationUser _friendA = null!;
        private ApplicationUser _friendB = null!;
        private int _wishId;

        public BookingConcurrencyTests(PostgresFixture database)
        {
            _database = database;
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            await using var db = _database.CreateDbContext();
            _owner = CreateUser("owner@example.test");
            _friendA = CreateUser("a@example.test");
            _friendB = CreateUser("b@example.test");
            db.Users.AddRange(_owner, _friendA, _friendB);
            db.Friendships.AddRange(
                new Friendship { RequesterId = _owner.Id, ReceiverId = _friendA.Id, Status = FriendshipStatus.Accepted },
                new Friendship { RequesterId = _owner.Id, ReceiverId = _friendB.Id, Status = FriendshipStatus.Accepted });
            var wish = new WishItem { Title = "Book", OwnerId = _owner.Id };
            db.WishItems.Add(wish);
            await db.SaveChangesAsync();
            _wishId = wish.Id;
        }

        public async Task DisposeAsync()
        {
            foreach (var context in _contexts)
            {
                await context.DisposeAsync();
            }
        }

        private static ApplicationUser CreateUser(string email) => new()
        {
            UserName = email,
            Email = email,
            FirstName = email,
            BirthDate = new DateOnly(1990, 1, 1)
        };

        /// <summary>A service for one "request" that has already read the wish in its current state.</summary>
        private async Task<WishItemService> RequestThatAlreadyReadTheWishAsync()
        {
            var context = _database.CreateDbContext();
            _contexts.Add(context);
            (await context.WishItems.FindAsync(_wishId)).Should().NotBeNull();
            return new WishItemService(Mapper, new WishItemRepository(context), new FriendshipRepository(context));
        }

        private async Task<WishItem> StoredWishAsync()
        {
            await using var db = _database.CreateDbContext();
            return (await db.WishItems.FindAsync(_wishId))!;
        }

        [Fact]
        public async Task Two_friends_booking_at_the_same_time_only_one_wins()
        {
            var requestA = await RequestThatAlreadyReadTheWishAsync();
            var requestB = await RequestThatAlreadyReadTheWishAsync();

            await requestA.BookWishAsync(_wishId, _friendA.Id);
            var act = () => requestB.BookWishAsync(_wishId, _friendB.Id);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            (await StoredWishAsync()).BookedByUser.Should().Be(_friendA.Id);
        }

        [Fact]
        public async Task Owner_edit_running_during_a_booking_keeps_the_booking()
        {
            var ownerEdit = await RequestThatAlreadyReadTheWishAsync();
            var booking = await RequestThatAlreadyReadTheWishAsync();

            await booking.BookWishAsync(_wishId, _friendA.Id);
            await ownerEdit.UpdateAsync(_wishId, _owner.Id, new UpdateWishItemDTO { Title = "New title" });

            var stored = await StoredWishAsync();
            stored.Title.Should().Be("New title");
            stored.IsBooked.Should().BeTrue();
            stored.BookedByUser.Should().Be(_friendA.Id);
        }

        [Fact]
        public async Task Late_unbook_cannot_release_someone_elses_new_booking()
        {
            await (await RequestThatAlreadyReadTheWishAsync()).BookWishAsync(_wishId, _friendA.Id);
            var lateUnbook = await RequestThatAlreadyReadTheWishAsync();
            await (await RequestThatAlreadyReadTheWishAsync()).UnBookWishAsync(_wishId, _friendA.Id);
            await (await RequestThatAlreadyReadTheWishAsync()).BookWishAsync(_wishId, _friendB.Id);

            var act = () => lateUnbook.UnBookWishAsync(_wishId, _friendA.Id);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            var stored = await StoredWishAsync();
            stored.IsBooked.Should().BeTrue();
            stored.BookedByUser.Should().Be(_friendB.Id);
        }
    }
}
