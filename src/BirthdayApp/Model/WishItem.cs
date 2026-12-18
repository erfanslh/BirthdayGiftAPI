namespace BirthdayApp.Model
{
    public class WishItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public string? Link { get; set; }
        public bool IsBooked { get; set; }
        public string? BookedByUser { get; set; }
        public string OwnerId { get; set; } = null!;

        /// <summary>When the owner deleted the wish; null while it is active (soft delete).</summary>
        public DateTime? DeletedAt { get; set; }

        public ApplicationUser? Owner { get; set; } 

    }
}
