using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore.Storage;

namespace BirthdayApp.Repository
{
    public interface IEmailVerificationCodeRepository
    {
        // the user's newest code (tracked), or null
        Task<EmailVerificationCode?> GetNewestAsync(string userId);
        Task AddAsync(EmailVerificationCode code);
        // deletes every code of the user; runs immediately
        Task DeleteForUserAsync(string userId);
        // atomically counts one try while the code is unused and below the limit; false when no try is left. Runs immediately.
        Task<bool> TryCountAttemptAsync(int codeId, int maxAttempts);
        // atomically marks an unused code as used; false when it was already used. Runs immediately.
        Task<bool> TryMarkUsedAsync(int codeId);
        Task SaveChangesAsync();
        // a transaction on the shared DbContext, so deleting old codes and adding the new one commit together
        Task<IDbContextTransaction> BeginTransactionAsync();
    }
}
