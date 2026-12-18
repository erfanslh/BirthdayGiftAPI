using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class RegisterValidatorTests
    {
        private readonly RegisterValidator _validator = new();

        private static RegisterDTO ValidDto() => new()
        {
            Name = "Alice",
            Email = "alice@example.com",
            Password = "Password1!",
            BirthDate = new DateOnly(1990, 5, 17)
        };

        [Fact]
        public void Valid_dto_has_no_errors()
        {
            var result = _validator.TestValidate(ValidDto());

            result.ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-an-email")]
        public void Invalid_email_has_error(string email)
        {
            var dto = ValidDto();
            dto.Email = email;

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.Email);
        }

        [Theory]
        [InlineData("")]
        [InlineData("1234567")]
        public void Empty_or_short_password_has_error(string password)
        {
            var dto = ValidDto();
            dto.Password = password;

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.Password);
        }

        [Fact]
        public void Password_with_exactly_8_characters_is_valid()
        {
            var dto = ValidDto();
            dto.Password = "Abcdef1!";

            var result = _validator.TestValidate(dto);

            result.ShouldNotHaveValidationErrorFor(x => x.Password);
        }

        [Theory]
        [InlineData("password1!")]   // no uppercase
        [InlineData("PASSWORD1!")]   // no lowercase
        [InlineData("Password!!")]   // no digit
        [InlineData("Password12")]   // no symbol
        public void Password_not_matching_identity_policy_has_error(string password)
        {
            var dto = ValidDto();
            dto.Password = password;

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.Password);
        }

        [Fact]
        public void Birth_date_in_the_future_has_error()
        {
            var dto = ValidDto();
            dto.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.BirthDate);
        }

        [Fact]
        public void Birth_date_before_1900_has_error()
        {
            var dto = ValidDto();
            dto.BirthDate = new DateOnly(1899, 12, 31);

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.BirthDate);
        }

        [Fact]
        public void Birth_date_today_is_valid()
        {
            var dto = ValidDto();
            dto.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow);

            var result = _validator.TestValidate(dto);

            result.ShouldNotHaveValidationErrorFor(x => x.BirthDate);
        }

        [Fact]
        public void Empty_name_has_error()
        {
            var dto = ValidDto();
            dto.Name = "";

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.Name);
        }

        [Fact]
        public void Name_longer_than_30_characters_has_error()
        {
            var dto = ValidDto();
            dto.Name = new string('a', 31);

            var result = _validator.TestValidate(dto);

            result.ShouldHaveValidationErrorFor(x => x.Name);
        }

        [Fact]
        public void Name_with_exactly_30_characters_is_valid()
        {
            var dto = ValidDto();
            dto.Name = new string('a', 30);

            var result = _validator.TestValidate(dto);

            result.ShouldNotHaveValidationErrorFor(x => x.Name);
        }
    }
}
