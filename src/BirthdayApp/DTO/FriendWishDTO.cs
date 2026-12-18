namespace BirthdayApp.DTO
{
    /// <summary>
    /// A wish as a friend of its owner sees it: whether it is booked and whether the viewer booked it,
    /// but never who booked it.
    /// </summary>
    public class FriendWishDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public string? Link { get; set; }
        public bool IsBooked { get; set; }
        public bool BookedByMe { get; set; }
        // true only for the booker, when the owner changed the wish after it was booked
        public bool UpdatedAfterYouBooked { get; set; }
    }
}
