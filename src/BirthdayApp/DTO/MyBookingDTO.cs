namespace BirthdayApp.DTO
{
    /// <summary>
    /// A gift the current user booked, with whose wish it is. Only ever returned to the booker.
    /// </summary>
    public class MyBookingDTO
    {
        public int WishId { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public string? Link { get; set; }
        public string OwnerId { get; set; } = null!;
        public string OwnerName { get; set; } = null!;
        public DateOnly? OwnerBirthDate { get; set; }
        public bool RemovedByOwner { get; set; }
        public bool UpdatedAfterYouBooked { get; set; }
    }
}
