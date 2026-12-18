using AwesomeAssertions;
using BirthdayApp.DTO;
using BirthdayApp.Services;

namespace BirthdayApp.Tests.DTO
{
    public class FriendWishDTOTests
    {
        [Fact]
        public void Friend_dto_never_says_who_booked()
        {
            typeof(FriendWishDTO).GetProperties().Select(p => p.Name)
                .Should().BeEquivalentTo("Id", "Title", "Description", "Link", "IsBooked", "BookedByMe", "UpdatedAfterYouBooked");
        }

        [Theory]
        [InlineData(nameof(IWishItemService.BookWishAsync), typeof(Task<FriendWishDTO>))]
        [InlineData(nameof(IWishItemService.UnBookWishAsync), typeof(Task<FriendWishDTO>))]
        public void Booking_methods_return_the_friend_dto(string method, Type expected)
        {
            typeof(IWishItemService).GetMethod(method)!.ReturnType.Should().Be(expected);
        }

        [Fact]
        public void No_service_method_returns_booker_ids()
        {
            typeof(IWishItemService).GetMethods()
                .SelectMany(m => m.ReturnType.GetGenericArguments().Concat([m.ReturnType]))
                .SelectMany(t => t.IsGenericType ? t.GetGenericArguments().Append(t) : [t])
                .Should().NotContain(t => t.GetProperty("BookedByUser") != null);
        }
    }
}
