using BirthdayApp.DTO;
using BirthdayApp.FluentValidation;
using FluentValidation.TestHelper;

namespace BirthdayApp.Tests.FluentValidation
{
    public class GoogleSignInValidatorTests
    {
        private readonly GoogleSignInValidator _validator = new();

        [Fact]
        public void A_token_has_no_errors()
        {
            _validator.TestValidate(new GoogleSignInDTO { IdToken = "header.payload.signature" })
                .ShouldNotHaveAnyValidationErrors();
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void An_empty_token_is_an_error(string idToken)
        {
            _validator.TestValidate(new GoogleSignInDTO { IdToken = idToken })
                .ShouldHaveValidationErrorFor(x => x.IdToken);
        }
    }
}
