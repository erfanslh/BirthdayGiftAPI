using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    /// <summary>
    /// Finds people to add as friends, and tells for each one how they relate to the caller.
    /// </summary>
    public class UserSearchService : IUserSearchService
    {
        private readonly IUserRepository _users;
        private readonly IFriendshipRepository _friendships;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMapper _mapper;

        public UserSearchService(IUserRepository users, IFriendshipRepository friendships,
            UserManager<ApplicationUser> userManager, IMapper mapper)
        {
            _users = users;
            _friendships = friendships;
            _userManager = userManager;
            _mapper = mapper;
        }

        public async Task<PagedResult<UserSearchResultDTO>> SearchAsync(string callerId, UserSearchQueryDTO search)
        {
            var query = search.Query.Trim();
            // Identity's own normalizer, the same one that filled NormalizedEmail.
            var normalizedEmail = _userManager.NormalizeEmail(query);

            // One extra row tells whether a next page exists, without counting everything.
            var found = await _users.SearchAsync(callerId, query, normalizedEmail,
                (search.Page - 1) * search.PageSize, search.PageSize + 1);
            var users = found.Take(search.PageSize).ToList();

            var friendships = users.Count == 0
                ? []
                : await _friendships.GetPendingOrAcceptedWithAsync(callerId, users.Select(u => u.Id).ToList());

            return new PagedResult<UserSearchResultDTO>
            {
                Items = users.Select(u => ToResult(u, callerId, friendships)).ToList(),
                Page = search.Page,
                PageSize = search.PageSize,
                HasMore = found.Count > search.PageSize
            };
        }

        // The database allows at most one Pending or Accepted row per pair, so FirstOrDefault is enough.
        private UserSearchResultDTO ToResult(ApplicationUser user, string callerId, IReadOnlyList<Friendship> friendships)
        {
            var result = _mapper.Map<UserSearchResultDTO>(user);
            var friendship = friendships.FirstOrDefault(f => f.RequesterId == user.Id || f.ReceiverId == user.Id);

            result.Relationship = friendship switch
            {
                null => UserRelationship.None,
                { Status: FriendshipStatus.Accepted } => UserRelationship.Friends,
                _ when friendship.RequesterId == callerId => UserRelationship.RequestSent,
                _ => UserRelationship.RequestReceived
            };
            result.RequestId = friendship?.Status == FriendshipStatus.Pending ? friendship.Id : null;
            return result;
        }
    }
}
