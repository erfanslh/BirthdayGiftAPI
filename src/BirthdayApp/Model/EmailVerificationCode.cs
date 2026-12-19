namespace BirthdayApp.Model
{
    /// <summary>
    /// A one-time code emailed to a new user to prove they own the address.
    /// Only the hash is stored; only the user's newest code counts.
    /// </summary>
    public class EmailVerificationCode
    {
        public int Id { get; set; }
        public string UserId { get; set; } = null!;
        public ApplicationUser? User { get; set; }
        public string CodeHash { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        // Wrong and right tries; once it reaches the limit the code can't be used any more.
        public int Attempts { get; set; }
        public DateTime? UsedAt { get; set; }
    }
}
