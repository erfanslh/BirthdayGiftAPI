using AwesomeAssertions;
using BirthdayApp.Options;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Tests.Options
{
    public class GoogleOptionsTests
    {
        private static ValidateOptionsResult Validate(GoogleOptions options) =>
            new DataAnnotationValidateOptions<GoogleOptions>(Microsoft.Extensions.Options.Options.DefaultName)
                .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        [Fact]
        public void Valid_options_pass()
        {
            Validate(new GoogleOptions { ClientId = "123.apps.googleusercontent.com" }).Succeeded.Should().BeTrue();
        }

        // Without a client id the token's audience can't be checked, so the app must not start.
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void Missing_client_id_fails(string clientId)
        {
            Validate(new GoogleOptions { ClientId = clientId }).Failed.Should().BeTrue();
        }
    }
}
