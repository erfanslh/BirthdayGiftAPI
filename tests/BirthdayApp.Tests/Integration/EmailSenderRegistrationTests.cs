using AwesomeAssertions;
using BirthdayApp.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class EmailSenderRegistrationTests : IAsyncLifetime
    {
        private readonly BirthdayApiFactory _factory;

        public EmailSenderRegistrationTests(PostgresFixture database)
        {
            _factory = new BirthdayApiFactory(database, fakeEmail: false);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public void App_sends_email_over_smtp()
        {
            _factory.Services.GetService<IEmailSender>().Should().BeOfType<SmtpEmailSender>();
        }
    }
}
