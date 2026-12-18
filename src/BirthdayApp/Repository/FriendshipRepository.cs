using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Repository
{
    public class FriendshipRepository : IFriendshipRepository
    {
        private readonly ApplicationDbContext _context;
        public FriendshipRepository(ApplicationDbContext dbContext)
        {
                _context = dbContext;
        }
        public async Task<Friendship> AddAsync(Friendship friendship)
        {
            await _context.Friendships.AddAsync(friendship);
            return friendship;
        }

        public async Task<Friendship?> AcceptedFriendshipAsync(string requesterId, string receiverId)
        {
            return await _context.Friendships.FirstOrDefaultAsync(x => x.RequesterId == requesterId && x.ReceiverId == receiverId && x.Status == FriendshipStatus.Accepted);
        }
        public async Task<Friendship?> PendingRequestAsync(string requsterId, string receiverId)
        {
            return await _context.Friendships.FirstOrDefaultAsync(x => x.RequesterId == requsterId && x.ReceiverId == receiverId && x.Status == FriendshipStatus.Pending);
        }

        public async Task<Friendship?> GetByIdAsync(int id)
        {
            return await _context.Friendships.FindAsync(id);
        }
        public async Task<Friendship?> GetFriendshipAsync(string requesterId, string receiverId)
        {
            return await _context.Friendships.FirstOrDefaultAsync(x => x.ReceiverId == receiverId && x.RequesterId == requesterId);
        }

        public async Task<IEnumerable<Friendship>> GetFriendsOfUserAsync(string userId)
        {
            return await _context.Friendships.AsNoTracking()
                .Include(x=> x.Requester)
                .Include(x=> x.Receiver)
                .Where(x => (x.RequesterId == userId || x.ReceiverId == userId) && (x.Status == FriendshipStatus.Accepted))
                .ToListAsync();
        }

        public async Task<IEnumerable<Friendship>> GetPendingRequestsAsync(string userId)
        {
            return await _context.Friendships.AsNoTracking()
                .Include(x => x.Receiver)
                .Include(x=> x.Requester)
                .Where(x => (x.RequesterId == userId || x.ReceiverId == userId) && (x.Status == FriendshipStatus.Pending))
                .ToListAsync();
        }

        public async Task<bool> ExistsActiveBetweenAsync(string userId, string otherUserId)
        {
            return await _context.Friendships.AnyAsync(x =>
                ((x.RequesterId == userId && x.ReceiverId == otherUserId) ||
                 (x.RequesterId == otherUserId && x.ReceiverId == userId)) &&
                x.Status != FriendshipStatus.Rejected);
        }

        public async Task<Friendship?> Remove(int id)
        {
            var findFriendship = await GetByIdAsync(id);
            if (findFriendship is null)
            {
                return null;
            }

            _context.Friendships.Remove(findFriendship);
            return findFriendship;
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }

        public async Task<bool> IsFriend(string requesterId, string receiverId)
        {
            var friend = await _context.Friendships.Where(x=> (x.RequesterId == requesterId || x.RequesterId == receiverId) && (x.ReceiverId == receiverId || x.ReceiverId == requesterId) && x.Status == FriendshipStatus.Accepted).FirstOrDefaultAsync();
            if (friend is null)
            {
                return false;
            }
            return true;
            
        }
    }
}
