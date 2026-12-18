using BirthdayApp.Model;

namespace BirthdayApp.Repository
{
    public interface IWishItemRepository
    {
        Task<IEnumerable<WishItem>> GetUserWishListAsync(string userId);
        Task <WishItem?> GetByIdAsync(int id);
        Task<WishItem> AddAsync(WishItem wishList);
        // wishes booked by the user, with their owner loaded, sorted by owner name then title
        Task<IEnumerable<WishItem>> GetBookedByUserAsync(string userId);
        Task<WishItem?> Remove(WishItem wishList);
        // Atomic booking writes: the check and the write happen in one SQL statement, so two requests
        // can never both succeed. They run immediately (no SaveChangesAsync) and return false when the
        // wish was not in the expected state any more.
        Task<bool> TryBookAsync(int wishId, string userId);
        Task<bool> TryUnbookAsync(int wishId, string userId);
        // releases every booking one user holds on the other's wishes, in both directions (deleted wishes too)
        Task ReleaseBookingsBetweenAsync(string userId, string otherUserId);
        Task SaveChangesAsync();
    }
}
