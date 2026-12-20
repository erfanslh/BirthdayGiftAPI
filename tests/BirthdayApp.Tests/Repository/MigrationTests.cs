using AwesomeAssertions;
using BirthdayApp.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace BirthdayApp.Tests.Repository
{
    /// <summary>
    /// Runs migrations step by step on a separate, throwaway database inside the test container
    /// to prove that upgrading an existing database keeps its data.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class MigrationTests : IAsyncLifetime
    {
        private const string InitialCreate = "20261217020938_InitialCreate";
        private const string BeforeEmailCodes = "20261218234059_AddWishItemBookedAtUpdatedAt";
        private const string BeforeOptionalBirthDate = "20261219113327_AddEmailVerificationCodes";
        private const string MakeBirthDateOptional = "20261219175808_MakeBirthDateOptional";

        private readonly PostgresFixture _database;
        private readonly string _databaseName = $"migration_{Guid.NewGuid():N}";
        private string _connectionString = null!;

        public MigrationTests(PostgresFixture database)
        {
            _database = database;
        }

        public async Task InitializeAsync()
        {
            await ExecuteOnServerAsync($"CREATE DATABASE \"{_databaseName}\"");
            _connectionString = new NpgsqlConnectionStringBuilder(_database.ConnectionString)
            {
                Database = _databaseName
            }.ConnectionString;
        }

        public async Task DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
        }

        private async Task ExecuteOnServerAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }

        private ApplicationDbContext CreateDbContext() => new(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(_connectionString).Options);

        private async Task<long> CountAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            return (long)(await command.ExecuteScalarAsync())!;
        }

        [Fact]
        public async Task Upgrading_from_InitialCreate_keeps_existing_wishes()
        {
            await using (var db = CreateDbContext())
            {
                await db.GetService<IMigrator>().MigrateAsync(InitialCreate);

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('owner', 'Owner', DATE '1990-01-01', false, false, false, false, 0);

                    INSERT INTO "Wishlists" ("Title", "IsBooked", "OwnerId")
                    VALUES ('Book', false, 'owner');
                    """);
            }

            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();
            }

            (await CountAsync("""SELECT COUNT(*) FROM "WishItems" WHERE "Title" = 'Book' AND "OwnerId" = 'owner'"""))
                .Should().Be(1);
        }

        [Fact]
        public async Task Upgrading_from_InitialCreate_leaves_existing_wishes_active()
        {
            await using (var db = CreateDbContext())
            {
                await db.GetService<IMigrator>().MigrateAsync(InitialCreate);

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('owner', 'Owner', DATE '1990-01-01', false, false, false, false, 0);

                    INSERT INTO "Wishlists" ("Title", "IsBooked", "OwnerId")
                    VALUES ('Book', false, 'owner');
                    """);
            }

            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();
            }

            (await CountAsync("""SELECT COUNT(*) FROM "WishItems" WHERE "Title" = 'Book' AND "DeletedAt" IS NULL"""))
                .Should().Be(1);
        }

        [Fact]
        public async Task Rolling_back_to_InitialCreate_keeps_existing_wishes()
        {
            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "FirstName", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('owner', 'Owner', DATE '1990-01-01', false, false, false, false, 0);

                    INSERT INTO "WishItems" ("Title", "IsBooked", "OwnerId")
                    VALUES ('Book', false, 'owner');
                    """);

                await db.GetService<IMigrator>().MigrateAsync(InitialCreate);
            }

            (await CountAsync("""SELECT COUNT(*) FROM "Wishlists" WHERE "Title" = 'Book' AND "OwnerId" = 'owner'"""))
                .Should().Be(1);
        }

        [Fact]
        public async Task Users_from_before_email_codes_are_marked_confirmed_so_they_can_still_log_in()
        {
            await using (var db = CreateDbContext())
            {
                await db.GetService<IMigrator>().MigrateAsync(BeforeEmailCodes);

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('old-user', 'Old', DATE '1990-01-01', false, false, false, false, 0);
                    """);
            }

            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();
            }

            (await CountAsync("""SELECT COUNT(*) FROM "AspNetUsers" WHERE "Id" = 'old-user' AND "EmailConfirmed" """))
                .Should().Be(1);
        }

        [Fact]
        public async Task Making_birth_date_optional_keeps_existing_birthdays_and_allows_users_without_one()
        {
            await using (var db = CreateDbContext())
            {
                await db.GetService<IMigrator>().MigrateAsync(BeforeOptionalBirthDate);

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('old-user', 'Old', DATE '1990-01-01', true, false, false, false, 0);
                    """);
            }

            await using (var db = CreateDbContext())
            {
                // Stops at this migration: later ones rename "Name", which the insert below still uses.
                await db.GetService<IMigrator>().MigrateAsync(MakeBirthDateOptional);

                // A Google user has no birthday at first.
                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('google-user', 'Google', NULL, true, false, false, false, 0);
                    """);
            }

            (await CountAsync("""SELECT COUNT(*) FROM "AspNetUsers" WHERE "Id" = 'old-user' AND "BirthDate" = DATE '1990-01-01'"""))
                .Should().Be(1);
            (await CountAsync("""SELECT COUNT(*) FROM "AspNetUsers" WHERE "Id" = 'google-user' AND "BirthDate" IS NULL"""))
                .Should().Be(1);
        }

        [Fact]
        public async Task Splitting_the_name_keeps_it_as_first_name_with_an_empty_last_name()
        {
            await using (var db = CreateDbContext())
            {
                await db.GetService<IMigrator>().MigrateAsync(MakeBirthDateOptional);

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "Name", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('old-user', 'Ann Lee', DATE '1990-01-01', true, false, false, false, 0);
                    """);
            }

            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();
            }

            (await CountAsync("""SELECT COUNT(*) FROM "AspNetUsers" WHERE "Id" = 'old-user' AND "FirstName" = 'Ann Lee' AND "LastName" = ''"""))
                .Should().Be(1);
        }

        [Fact]
        public async Task Rolling_back_the_name_split_joins_both_names_back_into_name()
        {
            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync();

                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "AspNetUsers"
                        ("Id", "FirstName", "LastName", "BirthDate", "EmailConfirmed", "PhoneNumberConfirmed",
                         "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ('new-user', 'Ann', 'Lee', DATE '1990-01-01', true, false, false, false, 0);
                    """);

                await db.GetService<IMigrator>().MigrateAsync(MakeBirthDateOptional);
            }

            (await CountAsync("""SELECT COUNT(*) FROM "AspNetUsers" WHERE "Id" = 'new-user' AND "Name" = 'Ann Lee'"""))
                .Should().Be(1);
        }
    }
}
