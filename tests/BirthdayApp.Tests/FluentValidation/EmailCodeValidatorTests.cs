using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class EmailCodeValidatorTests
    {
        private readonly VerifyEmailValidator _verify = new();
        private readonly ResendCodeValidator _resend = new();

        [Fact]
        public void Valid_verify_dto_has_no_errors()
        {
            _verify.TestValidate(new VerifyEmailDTO { Email = "a@example.com", Password = "x", Code = "012345" })
                .ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData("")]
        [InlineData("12345")]
        [InlineData("1234567")]
        [InlineData("12a456")]
        [InlineData(" 12345")]
        public void Code_must_be_exactly_six_digits(string code)
        {
            _verify.TestValidate(new VerifyEmailDTO { Email = "a@example.com", Password = "x", Code = code })
                .ShouldHaveValidationErrorFor(x => x.Code);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-an-email")]
        public void Verify_needs_a_valid_email(string email)
        {
            _verify.TestValidate(new VerifyEmailDTO { Email = email, Password = "x", Code = "123456" })
                .ShouldHaveValidationErrorFor(x => x.Email);
        }

        [Fact]
        public void Verify_needs_the_password()
        {
            _verify.TestValidate(new VerifyEmailDTO { Email = "a@example.com", Password = "", Code = "123456" })
                .ShouldHaveValidationErrorFor(x => x.Password);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-an-email")]
        public void Resend_needs_a_valid_email(string email)
        {
            _resend.TestValidate(new ResendCodeDTO { Email = email })
                .ShouldHaveValidationErrorFor(x => x.Email);
        }

        [Fact]
        public void Valid_resend_dto_has_no_errors()
        {
            _resend.TestValidate(new ResendCodeDTO { Email = "a@example.com" }).ShouldNotHaveAnyValidationErrors();
        }
    }
}
