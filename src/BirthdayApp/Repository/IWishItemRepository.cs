using BirthdayApp.Model;

namespace BirthdayApp.Repository
{
    public interface IWishItemRepository
    {
        Task<IEnumerable<WishItem>> GetUserWishListAsync(string userId);
        Task <WishItem?> GetByIdAsync(int id);
        Task<WishItem> AddAsync(WishItem wishList);
        Task<WishItem?> Remove(WishItem wishList);
        Task<WishItem?> Update(WishItem wishList);
        Task<IEnumerable<WishItem>> ViewFriendsWishList(string friendId);
        Task SaveChangesAsync();
    }
}
