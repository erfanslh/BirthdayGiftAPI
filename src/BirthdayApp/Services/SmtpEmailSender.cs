using BirthdayApp.Options;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace BirthdayApp.Services
{
    /// <summary>Sends email with MailKit to the SMTP server in <see cref="SmtpOptions"/> (Mailpit locally).</summary>
    public class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpOptions _options;

        public SmtpEmailSender(IOptions<SmtpOptions> options)
        {
            _options = options.Value;
        }

        public async Task SendAsync(string toAddress, string toName, EmailContent content, CancellationToken cancellationToken = default)
        {
            using var message = CreateMessage(toAddress, toName, content);
            using var client = new SmtpClient();

            await client.ConnectAsync(_options.Host, _options.Port, _options.Security, cancellationToken);
            // SmtpOptions validation guarantees both are set or neither.
            if (!string.IsNullOrEmpty(_options.Username) && !string.IsNullOrEmpty(_options.Password))
            {
                await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);
            }
            await client.SendAsync(new SendRequest(message), cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }

        private MimeMessage CreateMessage(string toAddress, string toName, EmailContent content)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
            message.To.Add(new MailboxAddress(toName, toAddress));
            message.Subject = content.Subject;
            message.Body = new BodyBuilder { HtmlBody = content.HtmlBody, TextBody = content.TextBody }.ToMessageBody();
            return message;
        }
    }
}
