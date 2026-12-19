using System.Collections.Concurrent;
using BirthdayApp.Services;

namespace BirthdayApp.Tests.Integration
{
    public sealed record SentEmail(string ToAddress, string ToName, EmailContent Content);

    /// <summary>Keeps sent emails in memory, so HTTP tests can read them (e.g. a verification code).</summary>
    public sealed class FakeEmailSender : IEmailSender
    {
        private readonly ConcurrentQueue<SentEmail> _sent = new();

        public IReadOnlyList<SentEmail> To(string address) =>
            _sent.Where(e => e.ToAddress == address).ToList();

        public IReadOnlyList<SentEmail> All => _sent.ToList();

        public Task SendAsync(string toAddress, string toName, EmailContent content, CancellationToken cancellationToken = default)
        {
            _sent.Enqueue(new SentEmail(toAddress, toName, content));
            return Task.CompletedTask;
        }
    }
}
