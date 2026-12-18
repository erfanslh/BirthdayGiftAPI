using AutoMapper;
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
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMapper _mapper;
        public FriendshipService(IFriendshipRepository repository, IMapper mapper, UserManager<ApplicationUser> userManager)
        {
            _repository = repository;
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

        public async Task<FriendshipDTO> AcceptedFriendsAsync(string requesterId, string receiverId)
        {
            var final = await _repository.AcceptedFriendshipAsync(requesterId, receiverId);
            if (final is null)
            {
                throw new NotFoundException("You have no friends yet");
            }
            return _mapper.Map<FriendshipDTO>(final);
        }
        public async Task<FriendshipDTO> PendingFriendRequestsAsync(string requesterId, string receiverId)
        {
            var final = await _repository.PendingRequestAsync(requesterId, receiverId);
            if (final is null)
            {
                throw new NotFoundException("You have not any friend Request received");
            }
            return _mapper.Map<FriendshipDTO>(final);
        }
        public async Task DeclineAsync(int friendshipId, string userId)
        {
            var request = await GetPendingRequestForReceiverAsync(friendshipId, userId);
            request.Status = FriendshipStatus.Rejected;
            await _repository.SaveChangesAsync();
        }

        public async Task<IEnumerable<FriendshipDTO>> GetFriendAsync(string userId)
        {
            var findFriendship = await _repository.GetFriendsOfUserAsync(userId);
            if (findFriendship is null)
            {
                throw new NotFoundException($"User with id: {userId} could not found");
            }
            return _mapper.Map<IEnumerable<FriendshipDTO>>(findFriendship);
             
        }

        public async Task<IEnumerable<FriendshipDTO>> GetPendingResultAsync(string userId)
        {
            var findFriendship = await _repository.GetPendingRequestsAsync(userId);
            if (findFriendship is null)
            {
                throw new NotFoundException($"User with id: {userId} could not found");
            }
            return _mapper.Map<IEnumerable<FriendshipDTO>>(findFriendship);
        }

        public async Task<FriendshipDTO> SendRequestAsync(string requesterId, string receiverId)
        {
            if (requesterId == receiverId)
            {
                throw new BadRequestException("You can not send a friend request to yourself.");
            }
            if (await _userManager.FindByIdAsync(receiverId) is null)
            {
                throw new NotFoundException("The user you want to add was not found.");
            }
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
            return _mapper.Map<FriendshipDTO>(newFriendship);
        }

        public async Task<FriendshipDTO> UndoRequestAsync(string requesterId, string receiverId)
        {
            var checkFriendship = await _repository.GetFriendshipAsync(requesterId, receiverId);
            if (checkFriendship is null)
            {
                throw new NotFoundException($"there is no Friendship between user id: {requesterId} and {receiverId} to undo Request");
            }
            if (checkFriendship.Status != FriendshipStatus.Pending)
            {
                throw new ConflictException("Only pending requests can be undone.");
            }

            await _repository.Remove(checkFriendship.Id);
            await _repository.SaveChangesAsync();
            return _mapper.Map<FriendshipDTO>(checkFriendship);
        }

        public async Task<FriendshipDTO> Unfriend(string requesterId,string receiverId)
        {
            var Findfriendship = await _repository.AcceptedFriendshipAsync(requesterId, receiverId);
            if (Findfriendship is null)
            {
                throw new NotFoundException($"You have no Friendship with {receiverId}");
            }
            await _repository.Remove(Findfriendship.Id);
            await _repository.SaveChangesAsync();
            return _mapper.Map<FriendshipDTO>(Findfriendship);

        }
    }
}
