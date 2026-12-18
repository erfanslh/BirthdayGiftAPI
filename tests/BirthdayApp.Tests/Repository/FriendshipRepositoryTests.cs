using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Repository
{
    [Collection(DatabaseCollection.Name)]
    public class FriendshipRepositoryTests : IAsyncLifetime
    {
        private const int MissingId = 999;

        private readonly PostgresFixture _database;
        private ApplicationDbContext _db = null!;
        private FriendshipRepository _repository = null!;
        private ApplicationUser _requester = null!;
        private ApplicationUser _receiver = null!;

        public FriendshipRepositoryTests(PostgresFixture database)
        {
            _database = database;
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _db = _database.CreateDbContext();
            _repository = new FriendshipRepository(_db);

            _requester = CreateUser("requester@example.test");
            _receiver = CreateUser("receiver@example.test");
            _db.Users.AddRange(_requester, _receiver);
            await _db.SaveChangesAsync();
        }

        public async Task DisposeAsync() => await _db.DisposeAsync();

        private static ApplicationUser CreateUser(string email) => new()
        {
            UserName = email,
            Email = email,
            Name = email,
            BirthDate = new DateOnly(1990, 1, 1)
        };

        private async Task<Friendship> AddFriendshipAsync(FriendshipStatus status)
        {
            var friendship = new Friendship
            {
                RequesterId = _requester.Id,
                ReceiverId = _receiver.Id,
                Status = status
            };
            _db.Friendships.Add(friendship);
            await _db.SaveChangesAsync();
            return friendship;
        }

        #region GetByIdAsync

        [Fact]
        public async Task GetByIdAsync_returns_null_when_not_found()
        {
            var result = await _repository.GetByIdAsync(MissingId);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GetByIdAsync_returns_friendship_when_found()
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Pending);

            var result = await _repository.GetByIdAsync(friendship.Id);

            result.Should().NotBeNull();
            result!.Id.Should().Be(friendship.Id);
        }

        #endregion

        #region GetFriendshipAsync

        [Fact]
        public async Task GetFriendshipAsync_returns_null_when_not_found()
        {
            var result = await _repository.GetFriendshipAsync(_requester.Id, _receiver.Id);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GetFriendshipAsync_returns_friendship_when_found()
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Pending);

            var result = await _repository.GetFriendshipAsync(_requester.Id, _receiver.Id);

            result.Should().NotBeNull();
            result!.Id.Should().Be(friendship.Id);
        }

        #endregion

        #region AcceptedFriendshipAsync

        [Fact]
        public async Task AcceptedFriendshipAsync_returns_null_when_not_found()
        {
            var result = await _repository.AcceptedFriendshipAsync(_requester.Id, _receiver.Id);

            result.Should().BeNull();
        }

        [Fact]
        public async Task AcceptedFriendshipAsync_returns_null_when_friendship_is_only_pending()
        {
            await AddFriendshipAsync(FriendshipStatus.Pending);

            var result = await _repository.AcceptedFriendshipAsync(_requester.Id, _receiver.Id);

            result.Should().BeNull();
        }

        [Fact]
        public async Task AcceptedFriendshipAsync_returns_friendship_when_accepted()
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Accepted);

            var result = await _repository.AcceptedFriendshipAsync(_requester.Id, _receiver.Id);

            result.Should().NotBeNull();
            result!.Id.Should().Be(friendship.Id);
        }

        #endregion

        #region Remove

        [Fact]
        public async Task Remove_returns_null_when_not_found()
        {
            var result = await _repository.Remove(MissingId);

            result.Should().BeNull();
        }

        [Fact]
        public async Task Remove_does_not_save_by_itself()
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Accepted);

            var result = await _repository.Remove(friendship.Id);

            result.Should().NotBeNull();
            await using var check = _database.CreateDbContext();
            (await check.Friendships.AnyAsync(f => f.Id == friendship.Id)).Should().BeTrue();
        }

        [Fact]
        public async Task Remove_deletes_friendship_after_save()
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Accepted);

            await _repository.Remove(friendship.Id);
            await _repository.SaveChangesAsync();

            await using var check = _database.CreateDbContext();
            (await check.Friendships.AnyAsync(f => f.Id == friendship.Id)).Should().BeFalse();
        }

        #endregion

        #region AddAsync

        private Friendship CreatePendingRequest() => new()
        {
            RequesterId = _requester.Id,
            ReceiverId = _receiver.Id,
            Status = FriendshipStatus.Pending
        };

        [Fact]
        public async Task AddAsync_does_not_save_by_itself()
        {
            await _repository.AddAsync(CreatePendingRequest());

            await using var check = _database.CreateDbContext();
            (await check.Friendships.CountAsync()).Should().Be(0);
        }

        [Fact]
        public async Task AddAsync_stores_friendship_after_save()
        {
            await _repository.AddAsync(CreatePendingRequest());
            await _repository.SaveChangesAsync();

            await using var check = _database.CreateDbContext();
            (await check.Friendships.CountAsync()).Should().Be(1);
        }

        #endregion
    }
}
