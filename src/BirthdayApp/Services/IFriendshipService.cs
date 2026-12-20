using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IFriendshipService
    {
        // returns the new request as the sender sees it (an outgoing item)
        Task<FriendRequestDTO> SendRequestAsync(string requesterId, string receiverId);
        Task UndoRequestAsync(string requesterId, string receiverId);
        Task AcceptAsync(int friendshipId, string userId);
        Task DeclineAsync(int friendshipId, string userId);
        // the user's friends (the other user of each accepted friendship); empty when none
        Task<IReadOnlyList<FriendDTO>> GetFriendsAsync(string userId);
        // the user's pending requests, split into incoming and outgoing; both empty when none
        Task<FriendRequestsDTO> GetPendingRequestsAsync(string userId);
        Task UnfriendAsync(string userId, string friendId);
    }
}
