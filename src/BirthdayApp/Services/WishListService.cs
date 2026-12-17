using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using System.Data;

namespace BirthdayApp.Services
{
    public class WishListService : IWishListServices
    {
        private readonly IMapper _mapper;
        private readonly IWishListRepository _wishRepository;
        private readonly IFriendshipRepository _friendshipRepository;
        public WishListService(IMapper mapper, IWishListRepository repository, IFriendshipRepository friendshipRepository)
        {
            _mapper = mapper;
            _wishRepository = repository;
            _friendshipRepository = friendshipRepository;
        }

        public async Task<WishListDTO> AddAsync(string userid, AddWishListDTO addWishListDTO)
        {
            var addWish = _mapper.Map<WishList>(addWishListDTO);
            addWish.OwnerId = userid;
            addWish.IsBooked = false;

            await _wishRepository.AddAsync(addWish);
            await _wishRepository.SaveChangesAsync();

            return _mapper.Map<WishListDTO>(addWish);
        }

        #region Book_Unbook
        public async Task<WishListDTO> BookWishAsync(int id, string bookedByUser)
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

            var checkFriend = await _friendshipRepository.IsFriend(bookWish.OwnerId, bookedByUser);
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
            return _mapper.Map<WishListDTO>(bookWish);

        }
        public async Task<WishListDTO> UnBookWishAsync(int id, string bookedByUser)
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
            return _mapper.Map<WishListDTO>(bookWish);
        }
        #endregion

        public async Task<WishListDTO> DeleteAsync(int id, string userid)
        {
            var findWish = await _wishRepository.GetByIdAsync(id);
            if (findWish == null || findWish.OwnerId != userid)
            {
                throw new NotFoundException($"There is no WishItem with ID: {id} for User: {userid}.");
            }
            await _wishRepository.Remove(findWish);
            await _wishRepository.SaveChangesAsync();

            return _mapper.Map<WishListDTO>(findWish);
        }

        public async Task<WishListDTO> GetByIdAsync(int id, string userid)
        {
            var findId = await _wishRepository.GetByIdAsync(id);
            if (findId == null || findId.OwnerId != userid)
            {
                throw new NotFoundException($"A wishlist with id: {id} could not be found");
            }
            return _mapper.Map<WishListDTO>(findId);
        }

        public async Task<IEnumerable<WishListDTO>> GetMyWishListAsync(string userid)
        {
            var getUserList = await _wishRepository.GetUserWishListAsync(userid);
            return _mapper.Map<IEnumerable<WishListDTO>>(getUserList);
        }

        public async Task<WishListDTO> UpdateAsync(int id, string userid, UpdateWishListDTO updateDto)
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

            await _wishRepository.Update(wishList);
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<WishListDTO>(updateDto);
        }

        public async Task<IEnumerable<WishListDTO>> ViewFriendsWishList(string friendId, string userid)
        {
            var checkFriendship = await _friendshipRepository.IsFriend(friendId, userid);
            if (checkFriendship != true)
            {
                throw new ForbiddenException($"You have no friendship with user {friendId} please send a friend request to view his/her wishlist");
            }
            var getFriendList = await _wishRepository.ViewFriendsWishList(friendId);
            if (getFriendList == null)
            {
                throw new NotFoundException($"There is no wishlist for user {friendId}");
            }
            return _mapper.Map<IEnumerable<WishListDTO>>(getFriendList);
        }
    }
}
