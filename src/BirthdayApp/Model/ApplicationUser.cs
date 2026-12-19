using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Model
{
    public class ApplicationUser : IdentityUser
    {
        public string Name { get; set; } = null!;
        // Null until the user sets it: Google sign-in gives no birthday.
        public DateOnly? BirthDate { get; set; }

        public ICollection<WishItem> WishItems { get; set; } = new List<WishItem>();

        public ICollection<Friendship> SentFriendRequests { get; set; } = new List<Friendship>();
        public ICollection<Friendship> ReceivedFriendRequests { get; set; } = new List<Friendship>();

    }
}
