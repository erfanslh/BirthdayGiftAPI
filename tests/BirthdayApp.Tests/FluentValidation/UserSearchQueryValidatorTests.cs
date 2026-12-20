using AwesomeAssertions;
using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class UserSearchQueryValidatorTests
    {
        private readonly UserSearchQueryValidator _validator = new();

        private static UserSearchQueryDTO ValidDto() => new() { Query = "ann", Page = 1, PageSize = 20 };

        [Fact]
        public void Valid_dto_has_no_errors()
        {
            _validator.TestValidate(ValidDto()).ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void Defaults_are_page_1_with_20_items()
        {
            var dto = new UserSearchQueryDTO { Query = "ann" };

            dto.Page.Should().Be(1);
            dto.PageSize.Should().Be(20);
            _validator.TestValidate(dto).ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("a")]
        [InlineData("   ")]
        [InlineData(" a ")]
        public void Query_shorter_than_2_characters_after_trimming_has_an_error(string? query)
        {
            var dto = ValidDto();
            dto.Query = query!;

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Query);
        }

        [Theory]
        [InlineData("an")]
        [InlineData(" an ")]
        public void Query_of_2_characters_is_valid(string query)
        {
            var dto = ValidDto();
            dto.Query = query;

            _validator.TestValidate(dto).ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void Query_longer_than_100_characters_has_an_error()
        {
            var dto = ValidDto();
            dto.Query = new string('a', 101);

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Query);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(1001)]
        public void Page_outside_1_to_1000_has_an_error(int page)
        {
            var dto = ValidDto();
            dto.Page = page;

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Page);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(51)]
        public void Page_size_outside_1_to_50_has_an_error(int pageSize)
        {
            var dto = ValidDto();
            dto.PageSize = pageSize;

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.PageSize);
        }
    }
}
