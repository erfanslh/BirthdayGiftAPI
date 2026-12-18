using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IWishItemService
    {
        // Owner-facing methods return MyWishDTO, which has no booking fields (surprise rule).
        Task<IEnumerable<MyWishDTO>> GetMyWishListAsync(string userid);
        // Friend-facing methods return FriendWishDTO: booking state, but never who booked.
        Task<IEnumerable<FriendWishDTO>> GetFriendWishesAsync(string friendId, string userid);
        Task<MyWishDTO> GetByIdAsync(int id, string userid);
        Task<MyWishDTO> UpdateAsync(int id, string userid, UpdateWishItemDTO updateDto);
        Task<MyWishDTO> DeleteAsync(int id, string userid);
        Task<MyWishDTO> AddAsync(string userid, AddWishItemDTO addWishItemDTO);
        Task<FriendWishDTO> BookWishAsync(int id, string bookedByUser);
        Task<FriendWishDTO> UnBookWishAsync(int id, string bookedByUser);
        // Only the caller's own bookings, so an owner never sees bookings on their wishes.
        Task<IEnumerable<MyBookingDTO>> GetMyBookingsAsync(string userId);
        

    }
}
