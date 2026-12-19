using AwesomeAssertions;
using BirthdayApp.Options;
using BirthdayApp.Services;
using MailKit.Security;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Sends real emails over SMTP to a Mailpit container and reads them back through its HTTP API.
    /// </summary>
    public class SmtpEmailSenderTests : IClassFixture<MailpitFixture>, IAsyncLifetime
    {
        private static readonly EmailContent Content = new("Hello", "<p>Hi <b>Ann</b></p>", "Hi Ann");

        private readonly MailpitFixture _mailpit;

        public SmtpEmailSenderTests(MailpitFixture mailpit)
        {
            _mailpit = mailpit;
        }

        public Task InitializeAsync() => _mailpit.DeleteAllMessagesAsync();

        public Task DisposeAsync() => Task.CompletedTask;

        private SmtpEmailSender CreateSender(string? username, string? password) => new(Microsoft.Extensions.Options.Options.Create(new SmtpOptions
        {
            Host = _mailpit.Host,
            Port = _mailpit.Port,
            FromAddress = "no-reply@birthdayapp.local",
            FromName = "Birthday App",
            Username = username,
            Password = password,
            Security = SecureSocketOptions.None
        }));

        private SmtpEmailSender CreateSender() => CreateSender(_mailpit.Username, _mailpit.Password);

        [Fact]
        public async Task Sent_email_arrives_with_sender_recipient_and_subject()
        {
            await CreateSender().SendAsync("ann@example.test", "Ann", Content);

            var message = (await _mailpit.MessagesAsync()).Should().ContainSingle().Which!;
            message["Subject"]!.GetValue<string>().Should().Be("Hello");
            message["From"]!["Address"]!.GetValue<string>().Should().Be("no-reply@birthdayapp.local");
            message["From"]!["Name"]!.GetValue<string>().Should().Be("Birthday App");
            message["To"]![0]!["Address"]!.GetValue<string>().Should().Be("ann@example.test");
            message["To"]![0]!["Name"]!.GetValue<string>().Should().Be("Ann");
        }

        [Fact]
        public async Task Sent_email_has_both_an_html_and_a_text_body()
        {
            await CreateSender().SendAsync("ann@example.test", "Ann", Content);

            var id = (await _mailpit.MessagesAsync()).Single()!["ID"]!.GetValue<string>();
            var message = await _mailpit.MessageAsync(id);
            message["HTML"]!.GetValue<string>().Should().Contain("<p>Hi <b>Ann</b></p>");
            message["Text"]!.GetValue<string>().Trim().Should().Be("Hi Ann");
        }

        [Fact]
        public async Task Sending_without_credentials_fails_when_the_server_requires_login()
        {
            var act = () => CreateSender(null, null).SendAsync("ann@example.test", "Ann", Content);

            await act.Should().ThrowAsync<MailKit.ServiceNotAuthenticatedException>();
            (await _mailpit.MessagesAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Sending_with_a_wrong_password_fails()
        {
            var act = () => CreateSender(_mailpit.Username, "wrong").SendAsync("ann@example.test", "Ann", Content);

            await act.Should().ThrowAsync<AuthenticationException>();
            (await _mailpit.MessagesAsync()).Should().BeEmpty();
        }
    }
}
