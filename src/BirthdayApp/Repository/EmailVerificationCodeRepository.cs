using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BirthdayApp.Repository
{
    public class EmailVerificationCodeRepository : IEmailVerificationCodeRepository
    {
        private readonly ApplicationDbContext _context;

        public EmailVerificationCodeRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<EmailVerificationCode?> GetNewestAsync(string userId)
        {
            return _context.EmailVerificationCodes
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public async Task AddAsync(EmailVerificationCode code)
        {
            await _context.EmailVerificationCodes.AddAsync(code);
        }

        public Task DeleteForUserAsync(string userId)
        {
            return _context.EmailVerificationCodes
                .Where(c => c.UserId == userId)
                .ExecuteDeleteAsync();
        }

        // One conditional UPDATE: parallel tries can't both see "4 tries used" and both get a 5th.
        public async Task<bool> TryCountAttemptAsync(int codeId, int maxAttempts)
        {
            var updated = await _context.EmailVerificationCodes
                .Where(c => c.Id == codeId && c.UsedAt == null && c.Attempts < maxAttempts)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Attempts, c => c.Attempts + 1));
            return updated == 1;
        }

        // One conditional UPDATE: two parallel verifies with the right code can't both succeed.
        public async Task<bool> TryMarkUsedAsync(int codeId)
        {
            var updated = await _context.EmailVerificationCodes
                .Where(c => c.Id == codeId && c.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, DateTime.UtcNow));
            return updated == 1;
        }

        public Task SaveChangesAsync()
        {
            return _context.SaveChangesAsync();
        }

        public Task<IDbContextTransaction> BeginTransactionAsync()
        {
            return _context.Database.BeginTransactionAsync();
        }
    }
}
