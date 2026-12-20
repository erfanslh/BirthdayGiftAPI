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
            FirstName = email,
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

        private async Task InsertAsync(ApplicationUser from, ApplicationUser to, FriendshipStatus status)
        {
            await using var db = _database.CreateDbContext();
            db.Friendships.Add(new Friendship { RequesterId = from.Id, ReceiverId = to.Id, Status = status });
            await db.SaveChangesAsync();
        }

        #region ExistsActiveBetweenAsync

        [Theory]
        [InlineData(FriendshipStatus.Pending, false)]
        [InlineData(FriendshipStatus.Accepted, false)]
        [InlineData(FriendshipStatus.Blocked, false)]
        [InlineData(FriendshipStatus.Pending, true)]
        [InlineData(FriendshipStatus.Accepted, true)]
        [InlineData(FriendshipStatus.Blocked, true)]
        public async Task ExistsActiveBetweenAsync_finds_active_relationship_in_either_direction(FriendshipStatus status, bool reversed)
        {
            if (reversed)
            {
                await InsertAsync(_receiver, _requester, status);
            }
            else
            {
                await InsertAsync(_requester, _receiver, status);
            }

            (await _repository.ExistsActiveBetweenAsync(_requester.Id, _receiver.Id)).Should().BeTrue();
        }

        [Fact]
        public async Task ExistsActiveBetweenAsync_ignores_rejected_requests()
        {
            await InsertAsync(_requester, _receiver, FriendshipStatus.Rejected);

            (await _repository.ExistsActiveBetweenAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
        }

        [Fact]
        public async Task ExistsActiveBetweenAsync_is_false_without_any_relationship()
        {
            (await _repository.ExistsActiveBetweenAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
        }

        #endregion

        #region Unique active friendship per pair (database constraint)

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Database_refuses_a_second_active_friendship_for_the_same_pair(bool reversed)
        {
            await InsertAsync(_requester, _receiver, FriendshipStatus.Pending);

            var act = () => reversed
                ? InsertAsync(_receiver, _requester, FriendshipStatus.Pending)
                : InsertAsync(_requester, _receiver, FriendshipStatus.Pending);

            var thrown = await act.Should().ThrowAsync<DbUpdateException>();
            thrown.Which.InnerException.Should().BeOfType<Npgsql.PostgresException>()
                .Which.SqlState.Should().Be(Npgsql.PostgresErrorCodes.UniqueViolation);
        }

        [Fact]
        public async Task Database_allows_a_new_request_after_a_rejected_one()
        {
            await InsertAsync(_requester, _receiver, FriendshipStatus.Rejected);

            var act = () => InsertAsync(_requester, _receiver, FriendshipStatus.Pending);

            await act.Should().NotThrowAsync();
        }

        #endregion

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

        [Theory]
        [InlineData(FriendshipStatus.Pending)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task AcceptedFriendshipAsync_returns_null_when_friendship_is_not_accepted(FriendshipStatus status)
        {
            await AddFriendshipAsync(status);

            (await _repository.AcceptedFriendshipAsync(_requester.Id, _receiver.Id)).Should().BeNull();
            (await _repository.AcceptedFriendshipAsync(_receiver.Id, _requester.Id)).Should().BeNull();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AcceptedFriendshipAsync_finds_the_friendship_from_either_side(bool askedByReceiver)
        {
            var friendship = await AddFriendshipAsync(FriendshipStatus.Accepted);

            var result = askedByReceiver
                ? await _repository.AcceptedFriendshipAsync(_receiver.Id, _requester.Id)
                : await _repository.AcceptedFriendshipAsync(_requester.Id, _receiver.Id);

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

        #region IsFriendAsync

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task IsFriendAsync_is_true_for_an_accepted_friendship_in_either_direction(bool reversed)
        {
            await InsertAsync(_requester, _receiver, FriendshipStatus.Accepted);

            var result = reversed
                ? await _repository.IsFriendAsync(_receiver.Id, _requester.Id)
                : await _repository.IsFriendAsync(_requester.Id, _receiver.Id);

            result.Should().BeTrue();
        }

        [Theory]
        [InlineData(FriendshipStatus.Pending)]
        [InlineData(FriendshipStatus.Rejected)]
        [InlineData(FriendshipStatus.Blocked)]
        public async Task IsFriendAsync_is_false_when_the_friendship_is_not_accepted(FriendshipStatus status)
        {
            await InsertAsync(_requester, _receiver, status);

            (await _repository.IsFriendAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
            (await _repository.IsFriendAsync(_receiver.Id, _requester.Id)).Should().BeFalse();
        }

        [Fact]
        public async Task IsFriendAsync_is_false_when_there_is_no_friendship()
        {
            (await _repository.IsFriendAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task IsFriendAsync_ignores_a_self_friendship_row(bool rowBelongsToSecondUser)
        {
            var self = rowBelongsToSecondUser ? _receiver : _requester;
            await InsertAsync(self, self, FriendshipStatus.Accepted);

            (await _repository.IsFriendAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
            (await _repository.IsFriendAsync(_receiver.Id, _requester.Id)).Should().BeFalse();
        }

        [Fact]
        public async Task IsFriendAsync_with_yourself_is_false()
        {
            await InsertAsync(_requester, _requester, FriendshipStatus.Accepted);

            (await _repository.IsFriendAsync(_requester.Id, _requester.Id)).Should().BeFalse();
        }

        [Fact]
        public async Task IsFriendAsync_ignores_friendships_with_other_users()
        {
            var other = CreateUser("other@example.test");
            _db.Users.Add(other);
            await _db.SaveChangesAsync();
            await InsertAsync(_requester, other, FriendshipStatus.Accepted);
            await InsertAsync(other, _receiver, FriendshipStatus.Accepted);

            (await _repository.IsFriendAsync(_requester.Id, _receiver.Id)).Should().BeFalse();
        }

        #endregion
    }
}
