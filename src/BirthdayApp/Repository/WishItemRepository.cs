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

        public Task<WishItem?> Remove(WishItem wishList)
        {
            _context.Remove(wishList);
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
                    .SetProperty(w => w.BookedByUser, userId));
            return updated == 1;
        }

        public async Task<bool> TryUnbookAsync(int wishId, string userId)
        {
            var updated = await _context.WishItems
                .Where(w => w.Id == wishId && w.IsBooked && w.BookedByUser == userId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.IsBooked, false)
                    .SetProperty(w => w.BookedByUser, (string?)null));
            return updated == 1;
        }

        public async Task<IEnumerable<WishItem>> ViewFriendsWishList(string friendId)
        {
            return await _context.WishItems.Where(x => x.OwnerId == friendId && x.IsBooked == false).AsNoTracking().ToListAsync();
        }
    }
}
