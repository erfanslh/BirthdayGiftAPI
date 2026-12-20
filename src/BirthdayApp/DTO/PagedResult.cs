namespace BirthdayApp.DTO
{
    /// <summary>
    /// One page of a longer list. There is no total count: <see cref="HasMore"/> says whether a next page exists.
    /// </summary>
    public class PagedResult<T>
    {
        public IReadOnlyList<T> Items { get; set; } = [];
        public int Page { get; set; }
        public int PageSize { get; set; }
        public bool HasMore { get; set; }
    }
}
