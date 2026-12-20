using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using AwesomeAssertions;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class RegisterValidatorTests
    {
        private readonly RegisterValidator _validator = new();

        private static RegisterDTO ValidDto() => new()
        {
            FirstName = "Alice",
            LastName = "Smith",
            Email = "alice@example.com",
            Password = "Password1!"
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

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_first_name_has_error(string firstName)
        {
            var dto = ValidDto();
            dto.FirstName = firstName;

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.FirstName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_last_name_has_error(string lastName)
        {
            var dto = ValidDto();
            dto.LastName = lastName;

            _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.LastName);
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
        public void Names_with_exactly_30_characters_are_valid()
        {
            var dto = ValidDto();
            dto.FirstName = new string('a', 30);
            dto.LastName = new string('b', 30);

            _validator.TestValidate(dto).ShouldNotHaveAnyValidationErrors();
        }

        // The birthday is asked later, on the profile; register doesn't have the field at all.
        [Fact]
        public void Register_has_no_birth_date()
        {
            typeof(RegisterDTO).GetProperty("BirthDate").Should().BeNull();
        }
    }
}
