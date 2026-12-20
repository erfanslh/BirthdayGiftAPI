using AutoMapper;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;
using System.Security.Claims;

namespace BirthdayApp.Services
{
    public class FriendshipService : IFriendshipService
        
    {
        private readonly IFriendshipRepository _repository;
        private readonly IWishItemRepository _wishRepository;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMapper _mapper;
        public FriendshipService(IFriendshipRepository repository, IWishItemRepository wishRepository,
            IMapper mapper, UserManager<ApplicationUser> userManager)
        {
            _repository = repository;
            _wishRepository = wishRepository;
            _mapper = mapper;
            _userManager = userManager;
        }

        public async Task AcceptAsync(int friendshipId, string userId)
        {
            var request = await GetPendingRequestForReceiverAsync(friendshipId, userId);
            request.Status = FriendshipStatus.Accepted;
            await _repository.SaveChangesAsync();
        }

        /// <summary>
        /// Loads a friend request that <paramref name="userId"/> may answer.
        /// A user who is not part of the request gets the same 404 as for a missing id,
        /// so they cannot learn that the request exists.
        /// </summary>
        private async Task<Friendship> GetPendingRequestForReceiverAsync(int friendshipId, string userId)
        {
            var request = await _repository.GetByIdAsync(friendshipId);
            if (request is null || (request.RequesterId != userId && request.ReceiverId != userId))
            {
                throw new NotFoundException("The requested friendship was not found.");
            }
            if (request.ReceiverId != userId)
            {
                throw new ForbiddenException("Only the receiver can answer this request.");
            }
            if (request.Status != FriendshipStatus.Pending)
            {
                throw new ConflictException("Only pending requests can be answered.");
            }
            return request;
        }

        public async Task DeclineAsync(int friendshipId, string userId)
        {
            var request = await GetPendingRequestForReceiverAsync(friendshipId, userId);
            request.Status = FriendshipStatus.Rejected;
            await _repository.SaveChangesAsync();
        }

        public async Task<IReadOnlyList<FriendDTO>> GetFriendsAsync(string userId)
        {
            var friends = await _repository.GetFriendsOfUserAsync(userId);
            return _mapper.Map<List<FriendDTO>>(friends);
        }

        public async Task<FriendRequestsDTO> GetPendingRequestsAsync(string userId)
        {
            var requests = await _repository.GetPendingRequestsAsync(userId);
            return new FriendRequestsDTO
            {
                Incoming = MapRequests(requests.Where(r => r.ReceiverId == userId), userId),
                Outgoing = MapRequests(requests.Where(r => r.RequesterId == userId), userId)
            };
        }

        // Each item shows the other user, so the mapper needs to know who is looking.
        private List<FriendRequestDTO> MapRequests(IEnumerable<Friendship> requests, string viewerId) =>
            _mapper.Map<List<FriendRequestDTO>>(requests, opt => opt.Items[AutoMapperProfile.ViewerId] = viewerId);

        public async Task<FriendRequestDTO> SendRequestAsync(string requesterId, string receiverId)
        {
            if (requesterId == receiverId)
            {
                throw new BadRequestException("You can not send a friend request to yourself.");
            }
            var receiver = await _userManager.FindByIdAsync(receiverId)
                ?? throw new NotFoundException("The user you want to add was not found.");
            if (await _repository.ExistsActiveBetweenAsync(requesterId, receiverId))
            {
                throw new ConflictException("A friend request or friendship with this user already exists.");
            }

            var newFriendship = new Friendship
            {
                ReceiverId = receiverId,
                RequesterId = requesterId,
                Status = FriendshipStatus.Pending
            };

            await _repository.AddAsync(newFriendship);
            await _repository.SaveChangesAsync();

            // The receiver was loaded above; it is the "other user" of the response.
            newFriendship.Receiver = receiver;
            return _mapper.Map<FriendRequestDTO>(newFriendship, opt => opt.Items[AutoMapperProfile.ViewerId] = requesterId);
        }

        public async Task UndoRequestAsync(string requesterId, string receiverId)
        {
            var checkFriendship = await _repository.GetFriendshipAsync(requesterId, receiverId);
            if (checkFriendship is null)
            {
                throw new NotFoundException("You have no friend request to this user to undo.");
            }
            if (checkFriendship.Status != FriendshipStatus.Pending)
            {
                throw new ConflictException("Only pending requests can be undone.");
            }

            await _repository.Remove(checkFriendship.Id);
            await _repository.SaveChangesAsync();
        }

        /// <summary>
        /// Either user of an accepted friendship can end it, no matter who sent the request.
        /// The bookings between the two are released in the same transaction, so a former friend
        /// never keeps holding a gift. The response does not depend on whether anything was booked.
        /// </summary>
        public async Task UnfriendAsync(string userId, string friendId)
        {
            var friendship = await _repository.AcceptedFriendshipAsync(userId, friendId);
            if (friendship is null)
            {
                throw new NotFoundException("You are not friends with this user.");
            }

            await using var transaction = await _repository.BeginTransactionAsync();
            await _repository.Remove(friendship.Id);
            await _repository.SaveChangesAsync();
            await _wishRepository.ReleaseBookingsBetweenAsync(userId, friendId);
            await transaction.CommitAsync();
        }
    }
}
