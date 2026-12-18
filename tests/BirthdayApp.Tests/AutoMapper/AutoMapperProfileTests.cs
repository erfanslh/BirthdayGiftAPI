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
                (typeof(AddWishListDTO), typeof(WishList)),
                (typeof(UpdateWishListDTO), typeof(WishList)),
                (typeof(UpdateWishListDTO), typeof(WishListDTO)),
                (typeof(WishList), typeof(WishListDTO)),
                (typeof(Friendship), typeof(FriendshipDTO)),
            });
        }
    }
}
