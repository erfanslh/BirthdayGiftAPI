using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options): base(options)
        {
                
        }
        public DbSet<WishItem> WishItems { get; set; }
        public DbSet<Friendship> Friendships { get; set; }
        public DbSet<EmailVerificationCode> EmailVerificationCodes { get; set; }
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model);

            // WishItem Table
            model.Entity<WishItem>()
                .HasOne(x => x.Owner)
                .WithMany(x => x.WishItems)
                .HasForeignKey(x => x.OwnerId);

            // Soft delete: every query skips deleted wishes unless it calls IgnoreQueryFilters().
            model.Entity<WishItem>()
                .HasQueryFilter(x => x.DeletedAt == null);

            // "My bookings" and releasing bookings look wishes up by their booker.
            model.Entity<WishItem>()
                .HasIndex(x => x.BookedByUser);


            // Friendship Table
            model.Entity<Friendship>()
                .HasOne(x => x.Requester)
                .WithMany(x => x.SentFriendRequests)
                .HasForeignKey(x => x.RequesterId)
                .OnDelete(DeleteBehavior.Restrict);

            model.Entity<Friendship>()
                .HasOne(x => x.Receiver)
                .WithMany(x => x.ReceivedFriendRequests)
                .HasForeignKey(x => x.ReceiverId)
                .OnDelete(DeleteBehavior.Restrict);

            // At most one active (Pending, Accepted, Blocked) friendship per pair of users, in either
            // direction. UserLowId/UserHighId are the two ids sorted, so A->B and B->A look the same;
            // the filtered unique index enforces it even when two requests arrive at the same time.
            model.Entity<Friendship>()
                .Property<string>(FriendshipUserLowId)
                .HasComputedColumnSql("LEAST(\"RequesterId\", \"ReceiverId\")", stored: true);

            model.Entity<Friendship>()
                .Property<string>(FriendshipUserHighId)
                .HasComputedColumnSql("GREATEST(\"RequesterId\", \"ReceiverId\")", stored: true);

            model.Entity<Friendship>()
                .HasIndex(FriendshipUserLowId, FriendshipUserHighId)
                .IsUnique()
                .HasFilter($"\"Status\" IN ({(int)FriendshipStatus.Pending}, {(int)FriendshipStatus.Accepted}, {(int)FriendshipStatus.Blocked})");


            // EmailVerificationCode Table: codes are deleted with their user and looked up by user.
            model.Entity<EmailVerificationCode>()
                .HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            model.Entity<EmailVerificationCode>()
                .HasIndex(x => x.UserId);
        }

        private const string FriendshipUserLowId = "UserLowId";
        private const string FriendshipUserHighId = "UserHighId";
    }
}
