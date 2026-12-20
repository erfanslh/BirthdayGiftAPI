using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Repository
{
    public class WishItemRepository : IWishItemRepository
    {
        private readonly ApplicationDbContext _context;
        public WishItemRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<WishItem> AddAsync(WishItem wishList)
        {
            await _context.WishItems.AddAsync(wishList);
            return wishList;
        }

        /// <summary>
        /// Soft delete: the row stays so its booker can still see it. Only DeletedAt changes,
        /// so a booking made meanwhile is not overwritten. Saved by the caller.
        /// </summary>
        public Task<WishItem?> Remove(WishItem wishList)
        {
            wishList.DeletedAt = DateTime.UtcNow;
            return Task.FromResult<WishItem?>(wishList);
        }

        public async Task<WishItem?> GetByIdAsync(int id)
        {
            return await _context.WishItems.FindAsync(id);
        }

        public async Task<IEnumerable<WishItem>> GetUserWishListAsync(string userId)
        {
            return await _context.WishItems.Where(x => x.OwnerId == userId).AsNoTracking().ToListAsync();
        }

        // Includes deleted wishes, so the booker learns the owner removed them.
        public async Task<IEnumerable<WishItem>> GetBookedByUserAsync(string userId)
        {
            return await _context.WishItems
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Include(w => w.Owner)
                .Where(w => w.BookedByUser == userId)
                .OrderBy(w => w.Owner!.FirstName)
                .ThenBy(w => w.Owner!.LastName)
                .ThenBy(w => w.Title)
                .ToListAsync();
        }

        public Task SaveChangesAsync()
        {
            return _context.SaveChangesAsync();
        }

        public async Task<bool> TryBookAsync(int wishId, string userId)
        {
            var updated = await _context.WishItems
                .Where(w => w.Id == wishId && !w.IsBooked)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.IsBooked, true)
                    .SetProperty(w => w.BookedByUser, userId)
                    .SetProperty(w => w.BookedAt, DateTime.UtcNow));
            return updated == 1;
        }

        public async Task<bool> TryUnbookAsync(int wishId, string userId)
        {
            var updated = await _context.WishItems
                .Where(w => w.Id == wishId && w.IsBooked && w.BookedByUser == userId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.IsBooked, false)
                    .SetProperty(w => w.BookedByUser, (string?)null)
                    .SetProperty(w => w.BookedAt, (DateTime?)null));
            return updated == 1;
        }

        public async Task ReleaseBookingsBetweenAsync(string userId, string otherUserId)
        {
            await _context.WishItems
                .IgnoreQueryFilters()
                .Where(w => (w.OwnerId == userId && w.BookedByUser == otherUserId)
                         || (w.OwnerId == otherUserId && w.BookedByUser == userId))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.IsBooked, false)
                    .SetProperty(w => w.BookedByUser, (string?)null)
                    .SetProperty(w => w.BookedAt, (DateTime?)null));
        }
    }
}
