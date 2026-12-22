using AwesomeAssertions;
using BirthdayApp.Model;
using BirthdayApp.Tests.Integration;

namespace BirthdayApp.Tests.Repository
{
    [Collection(DatabaseCollection.Name)]
    public class WishItemModelTests
    {
        private readonly PostgresFixture _database;

        public WishItemModelTests(PostgresFixture database)
        {
            _database = database;
        }

        [Fact]
        public async Task BookedByUser_is_indexed_because_bookings_are_looked_up_by_it()
        {
            await using var db = _database.CreateDbContext();

            db.Model.FindEntityType(typeof(WishItem))!.GetIndexes()
                .Should().Contain(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(WishItem.BookedByUser));
        }

        [Fact]
        public async Task Deleted_wishes_are_filtered_out_of_every_query_by_default()
        {
            await using var db = _database.CreateDbContext();

            db.Model.FindEntityType(typeof(WishItem))!.GetDeclaredQueryFilters().Should().NotBeEmpty();
        }
    }
}
