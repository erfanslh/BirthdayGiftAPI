namespace BirthdayApp.DTO
{
    /// <summary>Query string of GET /api/users: ?query=ann&amp;page=1&amp;pageSize=20.</summary>
    public class UserSearchQueryDTO
    {
        // An exact email, or the start of a first, last or full name.
        public string Query { get; set; } = null!;
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
