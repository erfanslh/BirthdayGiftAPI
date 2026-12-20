namespace BirthdayApp.DTO
{
    /// <summary>
    /// A user found by search. Never contains their email or birthday.
    /// </summary>
    public class UserSearchResultDTO
    {
        public string Id { get; set; } = null!;
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public UserRelationship Relationship { get; set; }
        // Only for a pending request (RequestSent / RequestReceived), for accept or reject.
        public int? RequestId { get; set; }
    }
}
