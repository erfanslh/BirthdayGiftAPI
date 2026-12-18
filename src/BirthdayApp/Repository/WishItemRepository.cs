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

        public Task<WishItem?> Update(WishItem wishList)
        {
            _context.WishItems.Update(wishList);
            return Task.FromResult(wishList)!;
        }

        public async Task<IEnumerable<WishItem>> ViewFriendsWishList(string friendId)
        {
            return await _context.WishItems.Where(x => x.OwnerId == friendId && x.IsBooked == false).AsNoTracking().ToListAsync();
        }
    }
}
