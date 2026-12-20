using AutoMapper;
using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class WishItemServiceTests
    {
        private const string OwnerId = "owner";
        private const string FriendId = "friend";
        private const string StrangerId = "stranger";
        private const int WishId = 1;

        private readonly IMapper _mapper = Substitute.For<IMapper>();
        private readonly IWishItemRepository _wishRepository = Substitute.For<IWishItemRepository>();
        private readonly IFriendshipRepository _friendshipRepository = Substitute.For<IFriendshipRepository>();
        private readonly WishItemService _service;

        public WishItemServiceTests()
        {
            _service = new WishItemService(_mapper, _wishRepository, _friendshipRepository);
        }

        private static WishItem CreateWish(bool isBooked = false, string? bookedByUser = null) => new()
        {
            Id = WishId,
            Title = "Book",
            OwnerId = OwnerId,
            IsBooked = isBooked,
            BookedByUser = bookedByUser
        };

        private static UpdateWishItemDTO CreateUpdateDto() => new() { Title = "New title" };

        // Update tests use the real AutoMapper profile so that mapping bugs are visible.
        private WishItemService CreateServiceWithRealMapper() => new(
            new MapperConfiguration(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance).CreateMapper(),
            _wishRepository,
            _friendshipRepository);

        #region Update

        [Fact]
        public async Task UpdateAsync_throws_when_wish_not_found()
        {
            _wishRepository.GetByIdAsync(WishId).Returns((WishItem?)null);

            var act = () => _service.UpdateAsync(WishId, OwnerId, CreateUpdateDto());

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateAsync_throws_when_user_is_not_owner()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());

            var act = () => _service.UpdateAsync(WishId, StrangerId, CreateUpdateDto());

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateAsync_applies_the_new_values_and_saves_once()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);
            var dto = new UpdateWishItemDTO { Title = "New title", Description = "New description", Link = "https://example.com/new" };

            await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, dto);

            wish.Title.Should().Be("New title");
            wish.Description.Should().Be("New description");
            wish.Link.Should().Be("https://example.com/new");
            await _wishRepository.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateAsync_records_when_the_wish_really_changed()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, new UpdateWishItemDTO { Title = "New title" });

            wish.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        }

        [Fact]
        public async Task UpdateAsync_with_the_same_values_does_not_record_a_change()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, new UpdateWishItemDTO { Title = "Book" });

            wish.UpdatedAt.Should().BeNull();
        }

        [Fact]
        public async Task UpdateAsync_keeps_the_booking_and_the_owner()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, CreateUpdateDto());

            wish.IsBooked.Should().BeTrue();
            wish.BookedByUser.Should().Be(FriendId);
            wish.OwnerId.Should().Be(OwnerId);
            wish.Id.Should().Be(WishId);
        }

        [Fact]
        public async Task UpdateAsync_returns_the_stored_wish()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());

            var result = await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, CreateUpdateDto());

            result.Id.Should().Be(WishId);
            result.Title.Should().Be("New title");
        }

        [Fact]
        public async Task UpdateAsync_stores_an_empty_link_as_null()
        {
            var wish = CreateWish();
            wish.Link = "https://example.com/old";
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            await CreateServiceWithRealMapper().UpdateAsync(WishId, OwnerId, new UpdateWishItemDTO { Title = "Book", Link = "" });

            wish.Link.Should().BeNull();
        }

        #endregion

        #region Delete

        [Fact]
        public async Task DeleteAsync_throws_when_wish_not_found()
        {
            _wishRepository.GetByIdAsync(WishId).Returns((WishItem?)null);

            var act = () => _service.DeleteAsync(WishId, OwnerId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().Remove(Arg.Any<WishItem>());
        }

        [Fact]
        public async Task DeleteAsync_throws_when_user_is_not_owner()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());

            var act = () => _service.DeleteAsync(WishId, StrangerId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().Remove(Arg.Any<WishItem>());
            await _wishRepository.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task DeleteAsync_removes_and_saves_when_user_is_owner()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            await _service.DeleteAsync(WishId, OwnerId);

            await _wishRepository.Received(1).Remove(wish);
            await _wishRepository.Received(1).SaveChangesAsync();
        }

        #endregion

        #region GetById

        [Fact]
        public async Task GetByIdAsync_throws_when_wish_not_found()
        {
            _wishRepository.GetByIdAsync(WishId).Returns((WishItem?)null);

            var act = () => _service.GetByIdAsync(WishId, OwnerId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }

        [Fact]
        public async Task GetByIdAsync_throws_when_user_is_not_owner()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());

            var act = () => _service.GetByIdAsync(WishId, StrangerId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
        }

        #endregion

        #region GetMyBookings

        [Fact]
        public async Task GetMyBookingsAsync_maps_the_wish_and_its_owner()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            wish.Owner = new ApplicationUser { Id = OwnerId, FirstName = "Olivia", BirthDate = new DateOnly(1990, 5, 17) };
            _wishRepository.GetBookedByUserAsync(FriendId).Returns(new List<WishItem> { wish });

            var result = (await CreateServiceWithRealMapper().GetMyBookingsAsync(FriendId)).Single();

            result.WishId.Should().Be(WishId);
            result.Title.Should().Be("Book");
            result.OwnerId.Should().Be(OwnerId);
            result.OwnerName.Should().Be("Olivia");
            result.OwnerBirthDate.Should().Be(new DateOnly(1990, 5, 17));
            result.RemovedByOwner.Should().BeFalse();
            result.UpdatedAfterYouBooked.Should().BeFalse();
        }

        [Fact]
        public async Task GetMyBookingsAsync_marks_a_wish_edited_after_booking()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            wish.BookedAt = DateTime.UtcNow.AddHours(-1);
            wish.UpdatedAt = DateTime.UtcNow;
            wish.Owner = new ApplicationUser { Id = OwnerId, FirstName = "Olivia" };
            _wishRepository.GetBookedByUserAsync(FriendId).Returns(new List<WishItem> { wish });

            var result = (await CreateServiceWithRealMapper().GetMyBookingsAsync(FriendId)).Single();

            result.UpdatedAfterYouBooked.Should().BeTrue();
        }

        [Fact]
        public async Task GetMyBookingsAsync_marks_a_deleted_wish_as_removed_by_owner()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            wish.DeletedAt = DateTime.UtcNow;
            wish.Owner = new ApplicationUser { Id = OwnerId, FirstName = "Olivia" };
            _wishRepository.GetBookedByUserAsync(FriendId).Returns(new List<WishItem> { wish });

            var result = (await CreateServiceWithRealMapper().GetMyBookingsAsync(FriendId)).Single();

            result.RemovedByOwner.Should().BeTrue();
        }

        #endregion

        #region GetFriendWishes

        [Fact]
        public async Task GetFriendWishesAsync_throws_when_users_are_not_friends()
        {
            _friendshipRepository.IsFriendAsync(OwnerId, StrangerId).Returns(false);

            var act = () => _service.GetFriendWishesAsync(OwnerId, StrangerId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            await _wishRepository.DidNotReceive().GetUserWishListAsync(Arg.Any<string>());
        }

        [Fact]
        public async Task GetFriendWishesAsync_returns_all_wishes_with_the_viewers_booking_state()
        {
            var mine = CreateWish(isBooked: true, bookedByUser: FriendId);
            var someoneElses = CreateWish(isBooked: true, bookedByUser: "other-friend");
            someoneElses.Id = 2;
            var free = CreateWish();
            free.Id = 3;
            _friendshipRepository.IsFriendAsync(OwnerId, FriendId).Returns(true);
            _wishRepository.GetUserWishListAsync(OwnerId).Returns(new List<WishItem> { mine, someoneElses, free });

            var result = (await CreateServiceWithRealMapper().GetFriendWishesAsync(OwnerId, FriendId)).ToList();

            result.Select(w => (w.Id, w.IsBooked, w.BookedByMe)).Should().BeEquivalentTo(new[]
            {
                (WishId, true, true),
                (2, true, false),
                (3, false, false),
            });
        }

        [Theory]
        [InlineData(FriendId, 1, true)]          // booker, edited after booking
        [InlineData(FriendId, -1, false)]        // booker, edited before booking
        [InlineData("other-friend", 1, false)]   // not the booker: never told
        public async Task GetFriendWishesAsync_tells_only_the_booker_about_a_later_edit(string viewer, int minutesAfterBooking, bool expected)
        {
            var bookedAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            wish.BookedAt = bookedAt;
            wish.UpdatedAt = bookedAt.AddMinutes(minutesAfterBooking);
            _friendshipRepository.IsFriendAsync(OwnerId, viewer).Returns(true);
            _wishRepository.GetUserWishListAsync(OwnerId).Returns(new List<WishItem> { wish });

            var result = (await CreateServiceWithRealMapper().GetFriendWishesAsync(OwnerId, viewer)).Single();

            result.UpdatedAfterYouBooked.Should().Be(expected);
        }

        #endregion

        #region Book

        [Fact]
        public async Task BookWishAsync_throws_when_wish_not_found()
        {
            _wishRepository.GetByIdAsync(WishId).Returns((WishItem?)null);

            var act = () => _service.BookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().TryBookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task BookWishAsync_throws_when_owner_books_own_wish()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            var act = () => _service.BookWishAsync(WishId, OwnerId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            wish.IsBooked.Should().BeFalse();
            await _friendshipRepository.DidNotReceive().IsFriendAsync(Arg.Any<string>(), Arg.Any<string>());
            await _wishRepository.DidNotReceive().TryBookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task BookWishAsync_owner_gets_the_same_error_whether_or_not_the_wish_is_booked()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish(isBooked: false));
            var unbooked = await FluentActions
                .Awaiting(() => _service.BookWishAsync(WishId, OwnerId))
                .Should().ThrowExactlyAsync<ForbiddenException>();

            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish(isBooked: true, bookedByUser: FriendId));
            var booked = await FluentActions
                .Awaiting(() => _service.BookWishAsync(WishId, OwnerId))
                .Should().ThrowExactlyAsync<ForbiddenException>();

            booked.Which.Message.Should().Be(unbooked.Which.Message);
            await _wishRepository.DidNotReceive().TryBookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task BookWishAsync_throws_when_users_are_not_friends()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);
            _friendshipRepository.IsFriendAsync(OwnerId, StrangerId).Returns(false);

            var act = () => _service.BookWishAsync(WishId, StrangerId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            wish.IsBooked.Should().BeFalse();
            await _wishRepository.DidNotReceive().TryBookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task BookWishAsync_throws_when_wish_is_already_booked()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: "other-friend");
            _wishRepository.GetByIdAsync(WishId).Returns(wish);
            _friendshipRepository.IsFriendAsync(OwnerId, FriendId).Returns(true);

            var act = () => _service.BookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
            wish.BookedByUser.Should().Be("other-friend");
            await _wishRepository.DidNotReceive().TryBookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task BookWishAsync_books_wish_for_friend()
        {
            var wish = CreateWish();
            _wishRepository.GetByIdAsync(WishId).Returns(wish);
            _friendshipRepository.IsFriendAsync(OwnerId, FriendId).Returns(true);
            _wishRepository.TryBookAsync(WishId, FriendId).Returns(true);

            await _service.BookWishAsync(WishId, FriendId);

            await _wishRepository.Received(1).TryBookAsync(WishId, FriendId);
            wish.IsBooked.Should().BeTrue();
            wish.BookedByUser.Should().Be(FriendId);
        }

        [Fact]
        public async Task BookWishAsync_throws_conflict_when_another_request_booked_first()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());
            _friendshipRepository.IsFriendAsync(OwnerId, FriendId).Returns(true);
            _wishRepository.TryBookAsync(WishId, FriendId).Returns(false);

            var act = () => _service.BookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<ConflictException>();
        }

        #endregion

        #region Unbook

        private const string OtherFriendId = "other-friend";

        [Fact]
        public async Task UnBookWishAsync_booker_releases_the_wish()
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            _wishRepository.GetByIdAsync(WishId).Returns(wish);
            _wishRepository.TryUnbookAsync(WishId, FriendId).Returns(true);

            await _service.UnBookWishAsync(WishId, FriendId);

            await _wishRepository.Received(1).TryUnbookAsync(WishId, FriendId);
            wish.IsBooked.Should().BeFalse();
            wish.BookedByUser.Should().BeNull();
        }

        [Fact]
        public async Task UnBookWishAsync_refuses_when_the_booking_changed_meanwhile()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish(isBooked: true, bookedByUser: FriendId));
            _wishRepository.TryUnbookAsync(WishId, FriendId).Returns(false);

            var act = () => _service.UnBookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
        }

        [Theory]
        [InlineData(OwnerId)]
        [InlineData(OtherFriendId)]
        [InlineData(StrangerId)]
        public async Task UnBookWishAsync_refuses_everyone_but_the_booker(string caller)
        {
            var wish = CreateWish(isBooked: true, bookedByUser: FriendId);
            _wishRepository.GetByIdAsync(WishId).Returns(wish);

            var act = () => _service.UnBookWishAsync(WishId, caller);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            wish.IsBooked.Should().BeTrue();
            wish.BookedByUser.Should().Be(FriendId);
            await _wishRepository.DidNotReceive().TryUnbookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task UnBookWishAsync_refuses_a_wish_that_is_not_booked()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish());

            var act = () => _service.UnBookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<ForbiddenException>();
            await _wishRepository.DidNotReceive().TryUnbookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task UnBookWishAsync_throws_when_wish_not_found()
        {
            _wishRepository.GetByIdAsync(WishId).Returns((WishItem?)null);

            var act = () => _service.UnBookWishAsync(WishId, FriendId);

            await act.Should().ThrowExactlyAsync<NotFoundException>();
            await _wishRepository.DidNotReceive().TryUnbookAsync(Arg.Any<int>(), Arg.Any<string>());
        }

        [Fact]
        public async Task UnBookWishAsync_owner_gets_the_same_error_whether_or_not_the_wish_is_booked()
        {
            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish(isBooked: false));
            var unbooked = await FluentActions
                .Awaiting(() => _service.UnBookWishAsync(WishId, OwnerId))
                .Should().ThrowAsync<Exception>();

            _wishRepository.GetByIdAsync(WishId).Returns(CreateWish(isBooked: true, bookedByUser: FriendId));
            var booked = await FluentActions
                .Awaiting(() => _service.UnBookWishAsync(WishId, OwnerId))
                .Should().ThrowAsync<Exception>();

            booked.Which.GetType().Should().Be(unbooked.Which.GetType());
            booked.Which.Message.Should().Be(unbooked.Which.Message);
        }

        #endregion
    }
}
