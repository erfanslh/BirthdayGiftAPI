using AwesomeAssertions;
using BirthdayApp.Options;
using BirthdayApp.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace BirthdayApp.Tests.Services
{
    public class GoogleTokenValidatorTests
    {
        private readonly GoogleTokenValidator _validator = new(
            Microsoft.Extensions.Options.Options.Create(new GoogleOptions { ClientId = "123.apps.googleusercontent.com" }),
            NullLogger<GoogleTokenValidator>.Instance);

        [Fact]
        public void Tokens_must_be_for_our_client_id_and_allow_a_little_clock_skew()
        {
            var settings = GoogleTokenValidator.CreateSettings("123.apps.googleusercontent.com");

            settings.Audience.Should().Equal("123.apps.googleusercontent.com");
            settings.IssuedAtClockTolerance.Should().Be(TimeSpan.FromSeconds(30));
            settings.ExpirationTimeClockTolerance.Should().Be(TimeSpan.FromSeconds(30));
        }

        [Theory]
        [InlineData("not-a-jwt")]
        [InlineData("a.b.c")]
        [InlineData("YWJj.YWJj.YWJj")]
        [InlineData("e30.e30.e30")]
        [InlineData("")]
        public async Task A_token_that_is_not_a_google_id_token_is_refused(string idToken)
        {
            (await _validator.ValidateAsync(idToken)).Should().BeNull();
        }
    }
}
