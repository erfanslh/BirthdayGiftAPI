using System.Security.Cryptography;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    /// <summary>Creates, emails and checks the one-time codes that confirm a user's email.</summary>
    public class VerificationCodeService : IVerificationCodeService
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
        public const int MaxAttempts = 5;

        private readonly IEmailVerificationCodeRepository _codes;
        private readonly IPasswordHasher<ApplicationUser> _hasher;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<VerificationCodeService> _logger;

        public VerificationCodeService(IEmailVerificationCodeRepository codes, IPasswordHasher<ApplicationUser> hasher,
            IEmailSender emailSender, ILogger<VerificationCodeService> logger)
        {
            _codes = codes;
            _hasher = hasher;
            _emailSender = emailSender;
            _logger = logger;
        }

        public async Task SendCodeAsync(ApplicationUser user)
        {
            var newest = await _codes.GetNewestAsync(user.Id);
            if (newest is not null && newest.CreatedAt > DateTime.UtcNow - ResendCooldown)
            {
                return;
            }

            // Cryptographically random: System.Random is predictable.
            var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            var now = DateTime.UtcNow;

            // Delete and insert commit together: the user never ends up with no code if saving fails.
            await using (var transaction = await _codes.BeginTransactionAsync())
            {
                await _codes.DeleteForUserAsync(user.Id);
                await _codes.AddAsync(new EmailVerificationCode
                {
                    UserId = user.Id,
                    // Salted, slow hash: a leaked database doesn't reveal live codes.
                    CodeHash = _hasher.HashPassword(user, code),
                    CreatedAt = now,
                    ExpiresAt = now + Lifetime
                });
                await _codes.SaveChangesAsync();
                await transaction.CommitAsync();
            }

            await SendAsync(user, EmailTemplates.Simple("Your Birthday App code", user.FirstName,
                $"Your verification code is {code}.",
                $"It expires in {Lifetime.TotalMinutes} minutes. If you didn't sign up, you can ignore this email."));
        }

        public Task SendAccountExistsAsync(ApplicationUser user)
        {
            return SendAsync(user, EmailTemplates.Simple("You already have an account", user.FirstName,
                "Someone (hopefully you) tried to sign up with this email address, but it already has an account.",
                "Log in with your password instead. If this wasn't you, you can ignore this email."));
        }

        public async Task<bool> VerifyAsync(ApplicationUser user, string code)
        {
            var stored = await _codes.GetNewestAsync(user.Id);
            if (stored is null || stored.UsedAt is not null || stored.ExpiresAt <= DateTime.UtcNow
                || !await _codes.TryCountAttemptAsync(stored.Id, MaxAttempts))
            {
                DummyPasswordHash.Verify(_hasher, code);
                return false;
            }

            var matches = _hasher.VerifyHashedPassword(user, stored.CodeHash, code) != PasswordVerificationResult.Failed;
            return matches && await _codes.TryMarkUsedAsync(stored.Id);
        }

        // The code is already saved, so a failed send is logged instead of failing the request: the user can resend.
        private async Task SendAsync(ApplicationUser user, EmailContent content)
        {
            try
            {
                await _emailSender.SendAsync(user.Email!, user.FullName, content);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Could not send \"{Subject}\" to user {UserId}", content.Subject, user.Id);
            }
        }
    }
}
