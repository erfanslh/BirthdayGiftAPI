using AwesomeAssertions;
using BirthdayApp.DTO;
using BirthdayApp.Services;

namespace BirthdayApp.Tests.DTO
{
    /// <summary>
    /// Surprise rule: what the owner gets back can never contain booking information.
    /// </summary>
    public class MyWishDTOTests
    {
        [Fact]
        public void Owner_dto_has_no_booking_fields()
        {
            typeof(MyWishDTO).GetProperties().Select(p => p.Name)
                .Should().BeEquivalentTo("Id", "Title", "Description", "Link");
        }

        [Theory]
        [InlineData(nameof(IWishItemService.AddAsync), typeof(Task<MyWishDTO>))]
        [InlineData(nameof(IWishItemService.GetByIdAsync), typeof(Task<MyWishDTO>))]
        [InlineData(nameof(IWishItemService.GetMyWishListAsync), typeof(Task<IEnumerable<MyWishDTO>>))]
        [InlineData(nameof(IWishItemService.UpdateAsync), typeof(Task<MyWishDTO>))]
        [InlineData(nameof(IWishItemService.DeleteAsync), typeof(Task<MyWishDTO>))]
        public void Owner_facing_service_methods_return_the_owner_dto(string method, Type expected)
        {
            typeof(IWishItemService).GetMethod(method)!.ReturnType.Should().Be(expected);
        }
    }
}
