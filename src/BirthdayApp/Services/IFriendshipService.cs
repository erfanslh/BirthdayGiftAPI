using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IFriendshipService
    {
        Task<FriendshipDTO> SendRequestAsync(string requesterId, string receiverId);
        Task<FriendshipDTO> UndoRequestAsync(string requesterId, string receiverId);
        Task AcceptAsync(int friendshipId, string userId);
        Task DeclineAsync(int friendshipId, string userId);
        Task<IEnumerable<FriendshipDTO>> GetFriendAsync(string userId);
        Task<IEnumerable<FriendshipDTO>> GetPendingResultAsync(string userId);
        Task<FriendshipDTO> UnfriendAsync(string userId, string friendId);
    }
}
