using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using System.Data;

namespace BirthdayApp.Services
{
    public class WishItemService : IWishItemService
    {
        private readonly IMapper _mapper;
        private readonly IWishItemRepository _wishRepository;
        private readonly IFriendshipRepository _friendshipRepository;
        public WishItemService(IMapper mapper, IWishItemRepository repository, IFriendshipRepository friendshipRepository)
        {
            _mapper = mapper;
            _wishRepository = repository;
            _friendshipRepository = friendshipRepository;
        }

        public async Task<WishItemDTO> AddAsync(string userid, AddWishItemDTO addWishItemDTO)
        {
            var addWish = _mapper.Map<WishItem>(addWishItemDTO);
            addWish.OwnerId = userid;
            addWish.IsBooked = false;

            await _wishRepository.AddAsync(addWish);
            await _wishRepository.SaveChangesAsync();

            return _mapper.Map<WishItemDTO>(addWish);
        }

        #region Book_Unbook
        public async Task<WishItemDTO> BookWishAsync(int id, string bookedByUser)
        {
            var bookWish = await _wishRepository.GetByIdAsync(id);
            if (bookWish == null)
            {
                throw new NotFoundException($"The item with id: {id} could not be found");
            }
            // Surprise rule: the owner check comes before the booked check, so the owner always
            // gets the same answer and never learns whether a friend booked the wish.
            if (bookedByUser == bookWish.OwnerId)
            {
                throw new ForbiddenException("You can not book your wish Item.");
            }

            var checkFriend = await _friendshipRepository.IsFriendAsync(bookWish.OwnerId, bookedByUser);
            if (checkFriend != true)
            {
                throw new ForbiddenException($"You have no friendship with user {bookWish.OwnerId} please send a friend request to view his/her wishlist");
            }
            if (bookWish.IsBooked)
            {
                throw new ConflictException($"The Item that you requested {bookWish.Title} is already booked by another person");
            }
            bookWish.IsBooked = true;
            bookWish.BookedByUser = bookedByUser;

            await _wishRepository.Update(bookWish);
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<WishItemDTO>(bookWish);

        }
        public async Task<WishItemDTO> UnBookWishAsync(int id, string bookedByUser)
        {
            var bookWish = await _wishRepository.GetByIdAsync(id);
            if (bookWish == null || bookWish.IsBooked == false)
            {
                throw new NotFoundException($"The item with id: {id} is not booked or could not be found");
            }
            if (bookedByUser != bookWish.OwnerId)
            {
                throw new ForbiddenException("You have not booked this item");
            }

            bookWish.IsBooked = false;
            bookWish.BookedByUser = null;

            await _wishRepository.Update(bookWish);
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<WishItemDTO>(bookWish);
        }
        #endregion

        public async Task<WishItemDTO> DeleteAsync(int id, string userid)
        {
            var findWish = await _wishRepository.GetByIdAsync(id);
            if (findWish == null || findWish.OwnerId != userid)
            {
                throw new NotFoundException($"There is no WishItem with ID: {id} for User: {userid}.");
            }
            await _wishRepository.Remove(findWish);
            await _wishRepository.SaveChangesAsync();

            return _mapper.Map<WishItemDTO>(findWish);
        }

        public async Task<WishItemDTO> GetByIdAsync(int id, string userid)
        {
            var findId = await _wishRepository.GetByIdAsync(id);
            if (findId == null || findId.OwnerId != userid)
            {
                throw new NotFoundException($"A wishlist with id: {id} could not be found");
            }
            return _mapper.Map<WishItemDTO>(findId);
        }

        public async Task<IEnumerable<WishItemDTO>> GetMyWishListAsync(string userid)
        {
            var getUserList = await _wishRepository.GetUserWishListAsync(userid);
            return _mapper.Map<IEnumerable<WishItemDTO>>(getUserList);
        }

        public async Task<WishItemDTO> UpdateAsync(int id, string userid, UpdateWishItemDTO updateDto)
        {
            var wishList = await _wishRepository.GetByIdAsync(id);
            if (wishList == null)
            {
                throw new NotFoundException($"The item with id: {id} could not be found");
            }
            if (wishList.OwnerId != userid)
            {
                throw new ForbiddenException("You can't update this item.");
            }

            _mapper.Map(updateDto, wishList);
            await _wishRepository.Update(wishList);
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<WishItemDTO>(wishList);
        }

        public async Task<IEnumerable<WishItemDTO>> ViewFriendsWishList(string friendId, string userid)
        {
            var checkFriendship = await _friendshipRepository.IsFriendAsync(friendId, userid);
            if (checkFriendship != true)
            {
                throw new ForbiddenException($"You have no friendship with user {friendId} please send a friend request to view his/her wishlist");
            }
            var getFriendList = await _wishRepository.ViewFriendsWishList(friendId);
            if (getFriendList == null)
            {
                throw new NotFoundException($"There is no wishlist for user {friendId}");
            }
            return _mapper.Map<IEnumerable<WishItemDTO>>(getFriendList);
        }
    }
}
