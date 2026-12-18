namespace BirthdayApp.DTO
{
    /// <summary>
    /// A wish as its owner sees it. It has no booking fields on purpose (surprise rule):
    /// the owner must never learn whether a wish is booked or by whom.
    /// </summary>
    public class MyWishDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public string? Link { get; set; }
    }
}
