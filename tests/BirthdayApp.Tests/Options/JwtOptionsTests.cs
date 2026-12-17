using AwesomeAssertions;
using BirthdayApp.Options;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Tests.Options
{
    public class JwtOptionsTests
    {
        private static JwtOptions ValidOptions() => new()
        {
            Key = new string('k', 32),
            Issuer = "BirthdayAPI",
            Audience = "BirthdayAppUsers",
            ExpiryMinutes = 60
        };

        private static ValidateOptionsResult Validate(JwtOptions options) =>
            new DataAnnotationValidateOptions<JwtOptions>(Microsoft.Extensions.Options.Options.DefaultName)
                .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        [Fact]
        public void Valid_options_pass()
        {
            Validate(ValidOptions()).Succeeded.Should().BeTrue();
        }

        [Theory]
        [InlineData("")]
        [InlineData("too-short-key")]
        [InlineData("0123456789012345678901234567890")]
        public void Missing_or_short_key_fails(string key)
        {
            var options = ValidOptions();
            options.Key = key;

            Validate(options).Failed.Should().BeTrue();
        }

        [Fact]
        public void Missing_issuer_fails()
        {
            var options = ValidOptions();
            options.Issuer = "";

            Validate(options).Failed.Should().BeTrue();
        }

        [Fact]
        public void Missing_audience_fails()
        {
            var options = ValidOptions();
            options.Audience = "";

            Validate(options).Failed.Should().BeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void Non_positive_expiry_fails(int expiryMinutes)
        {
            var options = ValidOptions();
            options.ExpiryMinutes = expiryMinutes;

            Validate(options).Failed.Should().BeTrue();
        }
    }
}
