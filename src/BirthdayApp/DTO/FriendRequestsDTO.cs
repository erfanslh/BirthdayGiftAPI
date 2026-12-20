namespace BirthdayApp.DTO
{
    /// <summary>
    /// My pending friend requests: the ones I received (I can accept or reject) and the ones I sent (I can undo).
    /// Each list is newest first.
    /// </summary>
    public class FriendRequestsDTO
    {
        public IReadOnlyList<FriendRequestDTO> Incoming { get; set; } = [];
        public IReadOnlyList<FriendRequestDTO> Outgoing { get; set; } = [];
    }
}
