using AwesomeAssertions;
using BirthdayApp.Options;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Tests.Options
{
    public class RateLimitOptionsTests
    {
        private static RateLimitOptions ValidOptions() => new() { PermitLimit = 10, WindowSeconds = 60 };

        private static ValidateOptionsResult Validate(RateLimitOptions options) =>
            new DataAnnotationValidateOptions<RateLimitOptions>(Microsoft.Extensions.Options.Options.DefaultName)
                .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        [Fact]
        public void Valid_options_pass()
        {
            Validate(ValidOptions()).Succeeded.Should().BeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Non_positive_permit_limit_fails(int permitLimit)
        {
            var options = ValidOptions();
            options.PermitLimit = permitLimit;

            Validate(options).Failed.Should().BeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Non_positive_window_fails(int windowSeconds)
        {
            var options = ValidOptions();
            options.WindowSeconds = windowSeconds;

            Validate(options).Failed.Should().BeTrue();
        }

        [Theory]
        [InlineData(0, 60)]
        [InlineData(30, 0)]
        [InlineData(-1, 60)]
        public void Non_positive_search_limit_or_window_fails(int permitLimit, int windowSeconds)
        {
            var options = ValidOptions();
            options.SearchPermitLimit = permitLimit;
            options.SearchWindowSeconds = windowSeconds;

            Validate(options).Failed.Should().BeTrue();
        }

        [Fact]
        public void Search_defaults_are_thirty_requests_per_minute()
        {
            var options = new RateLimitOptions();

            options.SearchPermitLimit.Should().Be(30);
            options.SearchWindowSeconds.Should().Be(60);
        }

        [Fact]
        public void Defaults_are_ten_requests_per_minute()
        {
            var options = new RateLimitOptions();

            options.PermitLimit.Should().Be(10);
            options.WindowSeconds.Should().Be(60);
        }
    }
}
