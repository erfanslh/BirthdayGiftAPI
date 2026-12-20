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
                (typeof(Friendship), typeof(FriendshipDTO)),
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
            var bob = new ApplicationUser { Id = "bob", FirstName = "Bob", LastName = "Stone" };
            var mapper = _configuration.CreateMapper();

            mapper.Map<MyBookingDTO>(new WishItem { Title = "Book", OwnerId = ann.Id, Owner = ann }).OwnerName.Should().Be("Ann Lee");
            var friendship = mapper.Map<FriendshipDTO>(new Friendship { Requester = ann, Receiver = bob });
            friendship.RequesterName.Should().Be("Ann Lee");
            friendship.ReceiverName.Should().Be("Bob Stone");
        }
    }
}
