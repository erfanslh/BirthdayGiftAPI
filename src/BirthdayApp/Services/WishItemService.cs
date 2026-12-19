using AutoMapper;
using BirthdayApp.AutoMapper;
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

        private const string WishNotFound = "The wish could not be found.";
        private const string AlreadyBooked = "This wish is already booked.";
        private const string NotBookedByYou = "You have not booked this item.";
        private const string NotFriends = "You are not friends with this user.";

        public async Task<MyWishDTO> AddAsync(string userid, AddWishItemDTO addWishItemDTO)
        {
            var addWish = _mapper.Map<WishItem>(addWishItemDTO);
            addWish.OwnerId = userid;
            addWish.IsBooked = false;

            await _wishRepository.AddAsync(addWish);
            await _wishRepository.SaveChangesAsync();

            return _mapper.Map<MyWishDTO>(addWish);
        }

        #region Book_Unbook
        public async Task<FriendWishDTO> BookWishAsync(int id, string bookedByUser)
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

            if (!await _friendshipRepository.IsFriendAsync(bookWish.OwnerId, bookedByUser))
            {
                throw new ForbiddenException(NotFriends);
            }
            // The first check gives a quick answer; TryBookAsync is the one that counts, because another
            // request may have booked the wish after we read it.
            if (bookWish.IsBooked || !await _wishRepository.TryBookAsync(id, bookedByUser))
            {
                throw new ConflictException(AlreadyBooked);
            }

            // Mirror what the database now holds, for the response.
            bookWish.IsBooked = true;
            bookWish.BookedByUser = bookedByUser;
            bookWish.BookedAt = DateTime.UtcNow;
            return ToFriendWish(bookWish, bookedByUser);
        }
        public async Task<FriendWishDTO> UnBookWishAsync(int id, string bookedByUser)
        {
            var bookWish = await _wishRepository.GetByIdAsync(id);
            if (bookWish == null)
            {
                throw new NotFoundException(WishNotFound);
            }
            // Surprise rule: the owner check comes before any booking check, so the owner always
            // gets the same answer and never learns whether a friend booked the wish.
            if (bookedByUser == bookWish.OwnerId)
            {
                throw new ForbiddenException("You can not unbook your own wish.");
            }
            if (!bookWish.IsBooked || bookWish.BookedByUser != bookedByUser
                || !await _wishRepository.TryUnbookAsync(id, bookedByUser))
            {
                throw new ForbiddenException(NotBookedByYou);
            }

            bookWish.IsBooked = false;
            bookWish.BookedByUser = null;
            bookWish.BookedAt = null;
            return ToFriendWish(bookWish, bookedByUser);
        }
        #endregion

        public async Task<MyWishDTO> DeleteAsync(int id, string userid)
        {
            var wish = await GetOwnWishAsync(id, userid);
            await _wishRepository.Remove(wish);
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<MyWishDTO>(wish);
        }

        public async Task<MyWishDTO> GetByIdAsync(int id, string userid)
        {
            var wish = await GetOwnWishAsync(id, userid);
            return _mapper.Map<MyWishDTO>(wish);
        }

        public async Task<IEnumerable<MyWishDTO>> GetMyWishListAsync(string userid)
        {
            var getUserList = await _wishRepository.GetUserWishListAsync(userid);
            return _mapper.Map<IEnumerable<MyWishDTO>>(getUserList);
        }

        public async Task<MyWishDTO> UpdateAsync(int id, string userid, UpdateWishItemDTO updateDto)
        {
            var wish = await GetOwnWishAsync(id, userid);
            var before = (wish.Title, wish.Description, wish.Link);
            // The wish is tracked, so EF writes only the columns that changed (Title, Description, Link).
            // Calling Update() would mark every column modified and overwrite a booking made meanwhile.
            _mapper.Map(updateDto, wish);
            // Only a real change counts, so saving an unchanged form doesn't warn the booker.
            if (before != (wish.Title, wish.Description, wish.Link))
            {
                wish.UpdatedAt = DateTime.UtcNow;
            }
            await _wishRepository.SaveChangesAsync();
            return _mapper.Map<MyWishDTO>(wish);
        }

        /// <summary>
        /// Loads a wish that belongs to <paramref name="userid"/>. Someone else's wish gets the same 404
        /// as a missing id, so other users cannot learn which ids exist.
        /// </summary>
        private async Task<WishItem> GetOwnWishAsync(int id, string userid)
        {
            var wish = await _wishRepository.GetByIdAsync(id);
            if (wish is null || wish.OwnerId != userid)
            {
                throw new NotFoundException(WishNotFound);
            }
            return wish;
        }

        public async Task<IEnumerable<MyBookingDTO>> GetMyBookingsAsync(string userId)
        {
            var bookings = await _wishRepository.GetBookedByUserAsync(userId);
            return _mapper.Map<IEnumerable<MyBookingDTO>>(bookings);
        }

        public async Task<IEnumerable<FriendWishDTO>> GetFriendWishesAsync(string friendId, string userid)
        {
            if (!await _friendshipRepository.IsFriendAsync(friendId, userid))
            {
                throw new ForbiddenException(NotFriends);
            }
            var wishes = await _wishRepository.GetUserWishListAsync(friendId);
            return _mapper.Map<IEnumerable<FriendWishDTO>>(wishes, opt => opt.Items[AutoMapperProfile.ViewerId] = userid);
        }

        private FriendWishDTO ToFriendWish(WishItem wish, string viewerId) =>
            _mapper.Map<FriendWishDTO>(wish, opt => opt.Items[AutoMapperProfile.ViewerId] = viewerId);
    }
}
