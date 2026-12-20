using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IUserSearchService
    {
        // one page of users matching the query, each with its relationship to the caller
        Task<PagedResult<UserSearchResultDTO>> SearchAsync(string callerId, UserSearchQueryDTO search);
    }
}
