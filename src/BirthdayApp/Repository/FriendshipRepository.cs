using BirthdayApp.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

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

        public async Task<Friendship?> AcceptedFriendshipAsync(string userId, string otherUserId)
        {
            return await _context.Friendships.FirstOrDefaultAsync(x =>
                ((x.RequesterId == userId && x.ReceiverId == otherUserId) ||
                 (x.RequesterId == otherUserId && x.ReceiverId == userId)) &&
                x.Status == FriendshipStatus.Accepted);
        }

        public async Task<Friendship?> GetByIdAsync(int id)
        {
            return await _context.Friendships.FindAsync(id);
        }
        public async Task<Friendship?> GetFriendshipAsync(string requesterId, string receiverId)
        {
            return await _context.Friendships.FirstOrDefaultAsync(x => x.ReceiverId == receiverId && x.RequesterId == requesterId);
        }

        // Starts from the users, so each friend comes back once and the query never returns the caller.
        public async Task<IReadOnlyList<ApplicationUser>> GetFriendsOfUserAsync(string userId)
        {
            return await _context.Users.AsNoTracking()
                .Where(u => u.Id != userId && _context.Friendships.Any(f =>
                    f.Status == FriendshipStatus.Accepted &&
                    ((f.RequesterId == userId && f.ReceiverId == u.Id) ||
                     (f.ReceiverId == userId && f.RequesterId == u.Id))))
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .ToListAsync();
        }

        public async Task<IReadOnlyList<Friendship>> GetPendingRequestsAsync(string userId)
        {
            return await _context.Friendships.AsNoTracking()
                .Include(x => x.Receiver)
                .Include(x => x.Requester)
                .Where(x => (x.RequesterId == userId || x.ReceiverId == userId) && x.Status == FriendshipStatus.Pending)
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync();
        }

        public async Task<IReadOnlyList<Friendship>> GetPendingOrAcceptedWithAsync(string userId, IReadOnlyCollection<string> otherUserIds)
        {
            return await _context.Friendships.AsNoTracking()
                .Where(x => (x.Status == FriendshipStatus.Pending || x.Status == FriendshipStatus.Accepted) &&
                    ((x.RequesterId == userId && otherUserIds.Contains(x.ReceiverId)) ||
                     (x.ReceiverId == userId && otherUserIds.Contains(x.RequesterId))))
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

        public Task<IDbContextTransaction> BeginTransactionAsync()
        {
            return _context.Database.BeginTransactionAsync();
        }

        public async Task<bool> IsFriendAsync(string userId, string otherUserId)
        {
            return await _context.Friendships.AnyAsync(x =>
                ((x.RequesterId == userId && x.ReceiverId == otherUserId) ||
                 (x.RequesterId == otherUserId && x.ReceiverId == userId)) &&
                x.RequesterId != x.ReceiverId &&
                x.Status == FriendshipStatus.Accepted);
        }
    }
}
