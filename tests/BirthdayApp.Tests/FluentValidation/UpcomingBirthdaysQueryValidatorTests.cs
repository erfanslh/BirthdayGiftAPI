using AwesomeAssertions;
using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class UpcomingBirthdaysQueryValidatorTests
    {
        private readonly UpcomingBirthdaysQueryValidator _validator = new();

        [Fact]
        public void Default_is_30_days_and_valid()
        {
            var dto = new UpcomingBirthdaysQueryDTO();

            dto.Days.Should().Be(30);
            _validator.TestValidate(dto).ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData(1)]
        [InlineData(365)]
        public void Days_from_1_to_365_are_valid(int days)
        {
            _validator.TestValidate(new UpcomingBirthdaysQueryDTO { Days = days }).ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(366)]
        public void Days_outside_1_to_365_have_an_error(int days)
        {
            _validator.TestValidate(new UpcomingBirthdaysQueryDTO { Days = days }).ShouldHaveValidationErrorFor(x => x.Days);
        }
    }
}
