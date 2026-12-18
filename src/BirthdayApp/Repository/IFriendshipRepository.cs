using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore.Storage;

namespace BirthdayApp.Repository
{
    public interface IFriendshipRepository
    {
        // add a friend request
        Task <Friendship> AddAsync(Friendship friendship);
        Task <Friendship?> Remove(int id);
        // get a friendship by requester and receiver id
        Task<Friendship?> GetFriendshipAsync(string requesterId, string receiverId);
        // true only when an Accepted friendship exists between two different users, in either direction
        Task<bool> IsFriendAsync(string userId, string otherUserId);
        // true when a Pending, Accepted or Blocked friendship exists between the two users, in either direction
        Task<bool> ExistsActiveBetweenAsync(string userId, string otherUserId);
        // get all friends of a user
        Task<IEnumerable<Friendship>> GetFriendsOfUserAsync(string userId);
        // get all pending requests of a user
        Task<IEnumerable<Friendship>> GetPendingRequestsAsync(string userId);
        // get a friendship by id
        Task<Friendship?> GetByIdAsync(int id);
        // the Accepted friendship between the two users, in either direction
        Task<Friendship?> AcceptedFriendshipAsync(string userId, string otherUserId);
        Task SaveChangesAsync();
        // a transaction on the shared DbContext, so changes from several repositories commit together
        Task<IDbContextTransaction> BeginTransactionAsync();
    }
}
