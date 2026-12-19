using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Repository;
using BirthdayApp.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Repository
{
    [Collection(DatabaseCollection.Name)]
    public class EmailVerificationCodeRepositoryTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;
        private string _userId = null!;
        private string _otherUserId = null!;

        public EmailVerificationCodeRepositoryTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            await _database.ResetDatabaseAsync();
            _userId = (await _factory.CreateUserAsync("user@example.test")).Id;
            _otherUserId = (await _factory.CreateUserAsync("other@example.test")).Id;
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<int> AddCodeAsync(string userId, DateTime createdAt)
        {
            await using var db = _database.CreateDbContext();
            var code = new EmailVerificationCode
            {
                UserId = userId,
                CodeHash = "hash",
                CreatedAt = createdAt,
                ExpiresAt = createdAt.AddMinutes(15)
            };
            db.EmailVerificationCodes.Add(code);
            await db.SaveChangesAsync();
            return code.Id;
        }

        private async Task<EmailVerificationCode> StoredAsync(int id)
        {
            await using var db = _database.CreateDbContext();
            return await db.EmailVerificationCodes.AsNoTracking().SingleAsync(c => c.Id == id);
        }

        [Fact]
        public async Task GetNewestAsync_returns_the_users_newest_code()
        {
            await AddCodeAsync(_userId, DateTime.UtcNow.AddMinutes(-5));
            var newest = await AddCodeAsync(_userId, DateTime.UtcNow);
            await AddCodeAsync(_otherUserId, DateTime.UtcNow.AddMinutes(1));
            await using var db = _database.CreateDbContext();

            var code = await new EmailVerificationCodeRepository(db).GetNewestAsync(_userId);

            code!.Id.Should().Be(newest);
        }

        [Fact]
        public async Task DeleteForUserAsync_deletes_only_that_users_codes()
        {
            await AddCodeAsync(_userId, DateTime.UtcNow);
            var other = await AddCodeAsync(_otherUserId, DateTime.UtcNow);
            await using var db = _database.CreateDbContext();

            await new EmailVerificationCodeRepository(db).DeleteForUserAsync(_userId);

            (await db.EmailVerificationCodes.Select(c => c.Id).ToListAsync()).Should().Equal(other);
        }

        [Fact]
        public async Task Parallel_tries_never_get_past_the_limit()
        {
            var id = await AddCodeAsync(_userId, DateTime.UtcNow);

            var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
            {
                await using var db = _database.CreateDbContext();
                return await new EmailVerificationCodeRepository(db).TryCountAttemptAsync(id, 5);
            }));

            results.Count(counted => counted).Should().Be(5);
            (await StoredAsync(id)).Attempts.Should().Be(5);
        }

        [Fact]
        public async Task TryCountAttemptAsync_refuses_a_used_code()
        {
            var id = await AddCodeAsync(_userId, DateTime.UtcNow);
            await using var db = _database.CreateDbContext();
            var repository = new EmailVerificationCodeRepository(db);
            await repository.TryMarkUsedAsync(id);

            (await repository.TryCountAttemptAsync(id, 5)).Should().BeFalse();
        }

        [Fact]
        public async Task TryMarkUsedAsync_succeeds_only_once()
        {
            var id = await AddCodeAsync(_userId, DateTime.UtcNow);
            await using var db = _database.CreateDbContext();
            var repository = new EmailVerificationCodeRepository(db);

            (await repository.TryMarkUsedAsync(id)).Should().BeTrue();
            (await repository.TryMarkUsedAsync(id)).Should().BeFalse();
            (await StoredAsync(id)).UsedAt.Should().NotBeNull();
        }

        [Fact]
        public async Task Codes_are_deleted_with_their_user()
        {
            await AddCodeAsync(_userId, DateTime.UtcNow);
            await using var db = _database.CreateDbContext();

            await db.Users.Where(u => u.Id == _userId).ExecuteDeleteAsync();

            (await db.EmailVerificationCodes.AnyAsync(c => c.UserId == _userId)).Should().BeFalse();
        }
    }
}
