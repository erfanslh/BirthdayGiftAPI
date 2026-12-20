using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class UpdateProfileValidatorTests
    {
        private readonly UpdateProfileValidator _validator = new();

        private static UpdateProfileDTO ValidDto() => new()
        {
            FirstName = "Ann",
            LastName = "Lee",
            BirthDate = new DateOnly(1990, 5, 17)
        };

        [Fact]
        public void Valid_dto_has_no_errors()
        {
            _validator.TestValidate(ValidDto()).ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_names_have_errors(string name)
        {
            var dto = ValidDto();
            dto.FirstName = name;
            dto.LastName = name;

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.FirstName);
            result.ShouldHaveValidationErrorFor(x => x.LastName);
        }

        [Fact]
        public void Names_longer_than_30_characters_have_errors()
        {
            var dto = ValidDto();
            dto.FirstName = new string('a', 31);
            dto.LastName = new string('b', 31);

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.FirstName);
            result.ShouldHaveValidationErrorFor(x => x.LastName);
        }

        [Fact]
        public void Birth_date_in_the_future_has_error()
        {
            var dto = ValidDto();
            dto.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.BirthDate);
        }

        // A missing birthDate in the JSON arrives as 0001-01-01, so this also catches "no birthday sent".
        [Fact]
        public void Birth_date_before_1900_has_error()
        {
            var dto = ValidDto();
            dto.BirthDate = new DateOnly(1899, 12, 31);

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.BirthDate);
        }

        [Fact]
        public void Birth_date_today_is_valid()
        {
            var dto = ValidDto();
            dto.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow);

            _validator.TestValidate(dto).ShouldNotHaveValidationErrorFor(x => x.BirthDate);
        }
    }
}
