using AutoMapper;
using AutoMapper.Internal;
using AwesomeAssertions;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;
using Microsoft.Extensions.Logging.Abstractions;

namespace BirthdayApp.Tests.AutoMapper
{
    public class AutoMapperProfileTests
    {
        private readonly MapperConfiguration _configuration =
            new(cfg => cfg.AddProfile<AutoMapperProfile>(), NullLoggerFactory.Instance);

        [Fact]
        public void Configuration_is_valid()
        {
            _configuration.AssertConfigurationIsValid();
        }

        [Fact]
        public void Only_the_needed_maps_exist()
        {
            var maps = _configuration.Internal().GetAllTypeMaps()
                .Select(m => (m.SourceType, m.DestinationType));

            maps.Should().BeEquivalentTo(new[]
            {
                (typeof(RegisterDTO), typeof(ApplicationUser)),
                (typeof(UpdateProfileDTO), typeof(ApplicationUser)),
                (typeof(ApplicationUser), typeof(MeDTO)),
                (typeof(AddWishItemDTO), typeof(WishItem)),
                (typeof(UpdateWishItemDTO), typeof(WishItem)),
                (typeof(WishItem), typeof(FriendWishDTO)),
                (typeof(WishItem), typeof(MyBookingDTO)),
                (typeof(WishItem), typeof(MyWishDTO)),
                (typeof(ApplicationUser), typeof(FriendDTO)),
                (typeof(ApplicationUser), typeof(UserSearchResultDTO)),
                (typeof(ApplicationUser), typeof(UpcomingBirthdayDTO)),
                (typeof(Friendship), typeof(FriendRequestDTO)),
            });
        }

        [Theory]
        [InlineData("viewer", true)]
        [InlineData("someone-else", false)]
        public void Friend_dto_says_whether_the_viewer_booked_the_wish(string viewer, bool expected)
        {
            var wish = new WishItem { Id = 1, Title = "Book", OwnerId = "owner", IsBooked = true, BookedByUser = "viewer" };

            var dto = _configuration.CreateMapper().Map<FriendWishDTO>(wish, opt => opt.Items[AutoMapperProfile.ViewerId] = viewer);

            dto.IsBooked.Should().BeTrue();
            dto.BookedByMe.Should().Be(expected);
        }

        [Fact]
        public void Free_wish_is_not_booked_by_the_viewer()
        {
            var wish = new WishItem { Id = 1, Title = "Book", OwnerId = "owner" };

            var dto = _configuration.CreateMapper().Map<FriendWishDTO>(wish, opt => opt.Items[AutoMapperProfile.ViewerId] = "viewer");

            dto.IsBooked.Should().BeFalse();
            dto.BookedByMe.Should().BeFalse();
        }

        [Fact]
        public void Adding_a_wish_with_an_empty_link_stores_null()
        {
            var wish = _configuration.CreateMapper().Map<WishItem>(new AddWishItemDTO { Title = "Book", Link = "" });

            wish.Link.Should().BeNull();
        }

        [Fact]
        public void Friends_see_the_full_name()
        {
            var ann = new ApplicationUser { Id = "ann", FirstName = "Ann", LastName = "Lee" };
            var mapper = _configuration.CreateMapper();

            mapper.Map<MyBookingDTO>(new WishItem { Title = "Book", OwnerId = ann.Id, Owner = ann }).OwnerName.Should().Be("Ann Lee");
        }

        [Theory]
        [InlineData("ann", "bob", "Bob", "Stone")]
        [InlineData("bob", "ann", "Ann", "Lee")]
        public void Friend_request_shows_the_other_user(string viewer, string otherId, string firstName, string lastName)
        {
            var ann = new ApplicationUser { Id = "ann", FirstName = "Ann", LastName = "Lee" };
            var bob = new ApplicationUser { Id = "bob", FirstName = "Bob", LastName = "Stone" };
            var sentAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            var request = new Friendship
            {
                Id = 7, RequesterId = ann.Id, Requester = ann, ReceiverId = bob.Id, Receiver = bob, CreatedAt = sentAt
            };

            var dto = _configuration.CreateMapper().Map<FriendRequestDTO>(request, opt => opt.Items[AutoMapperProfile.ViewerId] = viewer);

            dto.RequestId.Should().Be(7);
            dto.UserId.Should().Be(otherId);
            dto.FirstName.Should().Be(firstName);
            dto.LastName.Should().Be(lastName);
            dto.SentAt.Should().Be(sentAt);
        }
    }
}
