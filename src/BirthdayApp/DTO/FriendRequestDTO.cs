namespace BirthdayApp.DTO
{
    /// <summary>
    /// A pending friend request, seen from my side: the user is the other person
    /// (the sender for an incoming request, the receiver for an outgoing one).
    /// </summary>
    public class FriendRequestDTO
    {
        // For accept / reject.
        public int RequestId { get; set; }
        // The other user's id (for undo on an outgoing request).
        public string UserId { get; set; } = null!;
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public DateTime SentAt { get; set; }
    }
}
