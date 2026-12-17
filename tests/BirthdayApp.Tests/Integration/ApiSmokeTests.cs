using System.Net;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BirthdayApp.Tests.Integration
{
    [Collection(DatabaseCollection.Name)]
    public class ApiSmokeTests : IAsyncLifetime
    {
        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public ApiSmokeTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Swagger_document_returns_200()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/swagger/v1/swagger.json");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public void Api_uses_the_test_container_database()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            db.Database.GetConnectionString().Should().Be(_database.ConnectionString);
        }

        [Fact]
        public async Task Issued_token_is_accepted_by_a_protected_endpoint()
        {
            var user = await _factory.CreateUserAsync("smoke@example.test");
            var client = _factory.CreateClientFor(user);

            var response = await client.GetAsync("/api/WishList/MyWishList");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Protected_endpoint_without_token_returns_401()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/api/WishList/MyWishList");

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }
}
