using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IWishItemService
    {
        // Owner-facing methods return MyWishDTO, which has no booking fields (surprise rule).
        Task<IEnumerable<MyWishDTO>> GetMyWishListAsync(string userid);
        Task<IEnumerable<WishItemDTO>> ViewFriendsWishList(string friendId, string userid);
        Task<MyWishDTO> GetByIdAsync(int id, string userid);
        Task<MyWishDTO> UpdateAsync(int id, string userid, UpdateWishItemDTO updateDto);
        Task<MyWishDTO> DeleteAsync(int id, string userid);
        Task<MyWishDTO> AddAsync(string userid, AddWishItemDTO addWishItemDTO);
        Task<WishItemDTO> BookWishAsync(int id, string bookedByUser);
        Task<WishItemDTO> UnBookWishAsync(int id, string bookedByUser);
        

    }
}
