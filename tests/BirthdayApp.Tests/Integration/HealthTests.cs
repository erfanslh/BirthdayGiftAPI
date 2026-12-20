using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// GET /health tells machines (Docker, load balancers, monitors) whether the API can serve requests:
    /// 200 "Healthy" when PostgreSQL answers, 503 "Unhealthy" when it doesn't. Public, and never shows details.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class HealthTests : IAsyncLifetime
    {
        // Nothing listens on port 1, so the connection is refused at once.
        private const string UnreachableDatabase =
            "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2";

        private readonly BirthdayApiFactory _factory;

        public HealthTests(PostgresFixture database)
        {
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        [Fact]
        public async Task Healthy_without_a_token_when_the_database_answers()
        {
            var response = await _factory.CreateClient().GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
        }

        [Fact]
        public async Task Head_works_too()
        {
            var response = await _factory.CreateClient().SendAsync(new HttpRequestMessage(HttpMethod.Head, "/health"));

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Unhealthy_without_details_when_the_database_is_unreachable()
        {
            await using var noDatabase = _factory.WithWebHostBuilder(builder =>
                builder.UseSetting("ConnectionStrings:Default", UnreachableDatabase));

            var response = await noDatabase.CreateClient().GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await response.Content.ReadAsStringAsync()).Should().Be("Unhealthy");
        }

        // Anonymous, a wrong method gets the fallback policy's 401 (like every route); it never runs the check.
        [Fact]
        public async Task Other_methods_do_not_run_the_check()
        {
            var response = await _factory.CreateClient().PostAsync("/health", null);

            response.StatusCode.Should().NotBe(HttpStatusCode.OK).And.NotBe(HttpStatusCode.ServiceUnavailable);
            (await response.Content.ReadAsStringAsync()).Should().NotContain("Healthy");
        }
    }
}
