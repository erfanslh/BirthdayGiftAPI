using System.Reflection;
using AwesomeAssertions;
using BirthdayApp.DTO;

namespace BirthdayApp.Tests.DTO
{
    public class WishItemDTOTests
    {
        [Fact]
        public void BookedByUser_is_nullable()
        {
            var property = typeof(WishItemDTO).GetProperty(nameof(WishItemDTO.BookedByUser))!;

            new NullabilityInfoContext().Create(property).ReadState
                .Should().Be(NullabilityState.Nullable);
        }
    }
}
