using AwesomeAssertions;
using BirthdayApp.Options;
using Microsoft.Extensions.Options;

namespace BirthdayApp.Tests.Options
{
    public class SmtpOptionsTests
    {
        private static SmtpOptions ValidOptions() => new()
        {
            Host = "localhost",
            Port = 1025,
            FromAddress = "no-reply@birthdayapp.local",
            FromName = "Birthday App"
        };

        private static ValidateOptionsResult Validate(SmtpOptions options) =>
            new DataAnnotationValidateOptions<SmtpOptions>(Microsoft.Extensions.Options.Options.DefaultName)
                .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        [Fact]
        public void Valid_options_pass()
        {
            Validate(ValidOptions()).Succeeded.Should().BeTrue();
        }

        [Fact]
        public void Missing_host_fails()
        {
            var options = ValidOptions();
            options.Host = "";

            Validate(options).Failed.Should().BeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(65536)]
        public void Port_out_of_range_fails(int port)
        {
            var options = ValidOptions();
            options.Port = port;

            Validate(options).Failed.Should().BeTrue();
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-an-email")]
        public void Missing_or_invalid_from_address_fails(string fromAddress)
        {
            var options = ValidOptions();
            options.FromAddress = fromAddress;

            Validate(options).Failed.Should().BeTrue();
        }

        [Fact]
        public void Missing_from_name_fails()
        {
            var options = ValidOptions();
            options.FromName = "";

            Validate(options).Failed.Should().BeTrue();
        }
    }
}
