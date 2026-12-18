using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IWishItemService
    {
        Task<IEnumerable<WishItemDTO>> GetMyWishListAsync(string userid);
        Task<IEnumerable<WishItemDTO>> ViewFriendsWishList(string friendId, string userid);
        Task<WishItemDTO> GetByIdAsync(int id, string userid);
        Task<WishItemDTO> UpdateAsync(int id, string userid, UpdateWishItemDTO updateDto);
        Task<WishItemDTO> DeleteAsync(int id, string userid);
        Task<WishItemDTO> AddAsync(string userid, AddWishItemDTO addWishItemDTO);
        Task<WishItemDTO> BookWishAsync(int id, string bookedByUser);
        Task<WishItemDTO> UnBookWishAsync(int id, string bookedByUser);
        

    }
}
