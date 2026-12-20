using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Model
{
    public class ApplicationUser : IdentityUser
    {
        public string FirstName { get; set; } = null!;
        // Empty for users from before the name split, and for Google accounts without a family name.
        public string LastName { get; set; } = string.Empty;
        // Null until the user sets it: Google sign-in gives no birthday.
        public DateOnly? BirthDate { get; set; }

        // The name friends see. Not stored (EF Core skips get-only properties), so queries sort by FirstName, LastName.
        public string FullName => $"{FirstName} {LastName}".Trim();

        // Everything sign-up may leave out is set. Not stored, like FullName.
        public bool ProfileComplete =>
            !string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName) && BirthDate is not null;

        public ICollection<WishItem> WishItems { get; set; } = new List<WishItem>();

        public ICollection<Friendship> SentFriendRequests { get; set; } = new List<Friendship>();
        public ICollection<Friendship> ReceivedFriendRequests { get; set; } = new List<Friendship>();

    }
}
