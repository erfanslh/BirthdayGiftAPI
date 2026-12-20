using System.Text.RegularExpressions;
using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BirthdayApp.Tests.Services
{
    public class VerificationCodeServiceTests
    {
        private readonly IEmailVerificationCodeRepository _codes = Substitute.For<IEmailVerificationCodeRepository>();
        private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
        private readonly PasswordHasher<ApplicationUser> _hasher = new();
        private readonly VerificationCodeService _service;
        private readonly ApplicationUser _user = new() { Id = "user-1", Email = "ann@example.test", FirstName = "Ann" };

        private EmailVerificationCode? _added;
        private EmailContent? _sent;

        public VerificationCodeServiceTests()
        {
            _service = new VerificationCodeService(_codes, _hasher, _emailSender, NullLogger<VerificationCodeService>.Instance);
            _codes.AddAsync(Arg.Do<EmailVerificationCode>(c => _added = c));
            _emailSender.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<EmailContent>(c => _sent = c), Arg.Any<CancellationToken>());
        }

        private static string CodeIn(EmailContent email) => Regex.Match(email.TextBody, @"\b\d{6}\b").Value;

        private EmailVerificationCode StoredCode(string code, DateTime? createdAt = null, DateTime? usedAt = null)
        {
            var created = createdAt ?? DateTime.UtcNow;
            var stored = new EmailVerificationCode
            {
                Id = 7,
                UserId = _user.Id,
                CodeHash = _hasher.HashPassword(_user, code),
                CreatedAt = created,
                ExpiresAt = created + VerificationCodeService.Lifetime,
                UsedAt = usedAt
            };
            _codes.GetNewestAsync(_user.Id).Returns(stored);
            return stored;
        }

        [Fact]
        public async Task SendCodeAsync_emails_a_six_digit_code_to_the_user()
        {
            await _service.SendCodeAsync(_user);

            await _emailSender.Received(1).SendAsync("ann@example.test", "Ann", Arg.Any<EmailContent>(), Arg.Any<CancellationToken>());
            CodeIn(_sent!).Should().MatchRegex(@"^\d{6}$");
        }

        [Fact]
        public async Task SendCodeAsync_stores_only_a_hash_of_the_code_with_a_fifteen_minute_expiry()
        {
            await _service.SendCodeAsync(_user);

            var code = CodeIn(_sent!);
            _added!.UserId.Should().Be(_user.Id);
            _added.CodeHash.Should().NotContain(code);
            _hasher.VerifyHashedPassword(_user, _added.CodeHash, code).Should().NotBe(PasswordVerificationResult.Failed);
            _added.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow + VerificationCodeService.Lifetime, TimeSpan.FromSeconds(5));
            _added.Attempts.Should().Be(0);
            _added.UsedAt.Should().BeNull();
        }

        [Fact]
        public async Task SendCodeAsync_replaces_older_codes_in_one_transaction_before_sending()
        {
            var transaction = Substitute.For<IDbContextTransaction>();
            _codes.BeginTransactionAsync().Returns(transaction);

            await _service.SendCodeAsync(_user);

            Received.InOrder(() =>
            {
                _codes.BeginTransactionAsync();
                _codes.DeleteForUserAsync(_user.Id);
                _codes.AddAsync(Arg.Any<EmailVerificationCode>());
                _codes.SaveChangesAsync();
                transaction.CommitAsync(Arg.Any<CancellationToken>());
                _emailSender.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<EmailContent>(), Arg.Any<CancellationToken>());
            });
        }

        [Fact]
        public async Task SendCodeAsync_during_the_cooldown_does_nothing()
        {
            StoredCode("123456", createdAt: DateTime.UtcNow.AddSeconds(-30));

            await _service.SendCodeAsync(_user);

            await _codes.DidNotReceive().AddAsync(Arg.Any<EmailVerificationCode>());
            await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!);
        }

        [Fact]
        public async Task SendCodeAsync_after_the_cooldown_sends_a_new_code()
        {
            StoredCode("123456", createdAt: DateTime.UtcNow - VerificationCodeService.ResendCooldown - TimeSpan.FromSeconds(1));

            await _service.SendCodeAsync(_user);

            await _emailSender.Received(1).SendAsync("ann@example.test", "Ann", Arg.Any<EmailContent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task SendCodeAsync_keeps_going_when_the_email_cannot_be_sent()
        {
            _emailSender.SendAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromException(new IOException("SMTP down")));

            var act = () => _service.SendCodeAsync(_user);

            await act.Should().NotThrowAsync();
            await _codes.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task SendAccountExistsAsync_emails_the_owner_without_a_code()
        {
            await _service.SendAccountExistsAsync(_user);

            await _emailSender.Received(1).SendAsync("ann@example.test", "Ann", Arg.Any<EmailContent>(), Arg.Any<CancellationToken>());
            _sent!.Subject.Should().Contain("already have an account");
            Regex.IsMatch(_sent.TextBody, @"\b\d{6}\b").Should().BeFalse();
            await _codes.DidNotReceive().AddAsync(Arg.Any<EmailVerificationCode>());
        }

        [Fact]
        public async Task VerifyAsync_accepts_the_right_code_and_marks_it_used()
        {
            var stored = StoredCode("123456");
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(true);
            _codes.TryMarkUsedAsync(stored.Id).Returns(true);

            (await _service.VerifyAsync(_user, "123456")).Should().BeTrue();
            await _codes.Received(1).TryMarkUsedAsync(stored.Id);
        }

        [Fact]
        public async Task VerifyAsync_refuses_a_wrong_code_but_counts_the_try()
        {
            var stored = StoredCode("123456");
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(true);

            (await _service.VerifyAsync(_user, "654321")).Should().BeFalse();
            await _codes.Received(1).TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts);
            await _codes.DidNotReceive().TryMarkUsedAsync(Arg.Any<int>());
        }

        [Fact]
        public async Task VerifyAsync_refuses_the_right_code_when_no_try_is_left()
        {
            var stored = StoredCode("123456");
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(false);

            (await _service.VerifyAsync(_user, "123456")).Should().BeFalse();
            await _codes.DidNotReceive().TryMarkUsedAsync(Arg.Any<int>());
        }

        [Fact]
        public async Task VerifyAsync_refuses_an_expired_code()
        {
            var stored = StoredCode("123456", createdAt: DateTime.UtcNow - VerificationCodeService.Lifetime - TimeSpan.FromSeconds(1));
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(true);
            _codes.TryMarkUsedAsync(stored.Id).Returns(true);

            (await _service.VerifyAsync(_user, "123456")).Should().BeFalse();
        }

        [Fact]
        public async Task VerifyAsync_refuses_a_used_code()
        {
            var stored = StoredCode("123456", usedAt: DateTime.UtcNow);
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(true);
            _codes.TryMarkUsedAsync(stored.Id).Returns(true);

            (await _service.VerifyAsync(_user, "123456")).Should().BeFalse();
        }

        [Fact]
        public async Task VerifyAsync_refuses_when_the_user_has_no_code()
        {
            _codes.GetNewestAsync(_user.Id).Returns((EmailVerificationCode?)null);

            (await _service.VerifyAsync(_user, "123456")).Should().BeFalse();
        }

        [Fact]
        public async Task VerifyAsync_refuses_when_another_request_used_the_code_first()
        {
            var stored = StoredCode("123456");
            _codes.TryCountAttemptAsync(stored.Id, VerificationCodeService.MaxAttempts).Returns(true);
            _codes.TryMarkUsedAsync(stored.Id).Returns(false);

            (await _service.VerifyAsync(_user, "123456")).Should().BeFalse();
        }
    }
}
