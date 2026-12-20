using AwesomeAssertions;
using BirthdayApp.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace BirthdayApp.Tests.Repository
{
    [Collection(DatabaseCollection.Name)]
    public class DatabaseSmokeTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;

        public DatabaseSmokeTests(PostgresFixture database)
        {
            _database = database;
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public Task DisposeAsync() => Task.CompletedTask;

        [Fact]
        public async Task Database_is_reachable_and_all_migrations_are_applied()
        {
            await using var db = _database.CreateDbContext();

            (await db.Database.CanConnectAsync()).Should().BeTrue();
            (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
            (await db.Database.GetAppliedMigrationsAsync()).Should().Contain(m => m.EndsWith("_InitialCreate"));
        }

        [Fact]
        public async Task Reset_leaves_every_table_empty()
        {
            await using (var db = _database.CreateDbContext())
            {
                db.Users.Add(new BirthdayApp.Model.ApplicationUser
                {
                    UserName = "reset@example.test",
                    Email = "reset@example.test",
                    FirstName = "Reset",
                    BirthDate = new DateOnly(1990, 1, 1)
                });
                await db.SaveChangesAsync();
            }

            await _database.ResetDatabaseAsync();

            await using var check = _database.CreateDbContext();
            (await check.Users.CountAsync()).Should().Be(0);
        }
    }
}
