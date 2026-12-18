using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using BirthdayApp.Model;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// Response format contract: success is JSON or 204, errors are always ProblemDetails,
    /// enums are strings.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class ResponseFormatTests : IAsyncLifetime
    {
        private const string ProblemJson = "application/problem+json";

        private readonly PostgresFixture _database;
        private readonly BirthdayApiFactory _factory;

        public ResponseFormatTests(PostgresFixture database)
        {
            _database = database;
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => _database.ResetDatabaseAsync();

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private async Task<(HttpClient Requester, HttpClient Receiver, JsonElement Request)> SendRequestAsync()
        {
            var requester = await _factory.CreateUserAsync("requester@example.test");
            var receiver = await _factory.CreateUserAsync("receiver@example.test");
            var requesterClient = _factory.CreateClientFor(requester);

            var response = await requesterClient.PostAsync($"/api/friends/requests/{receiver.Id}", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
            return (requesterClient, _factory.CreateClientFor(receiver), body);
        }

        private static async Task ShouldBeProblemDetailsAsync(HttpResponseMessage response, HttpStatusCode status)
        {
            response.StatusCode.Should().Be(status);
            response.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("status").GetInt32().Should().Be((int)status);
            body.RootElement.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        }

        private static async Task ShouldBeNoContentAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
        }

        [Fact]
        public async Task Friendship_status_is_serialized_as_a_string()
        {
            var (_, _, request) = await SendRequestAsync();

            request.GetProperty("status").GetString().Should().Be(nameof(FriendshipStatus.Pending));
        }

        [Fact]
        public async Task Accepting_a_request_returns_204()
        {
            var (_, receiver, request) = await SendRequestAsync();

            var response = await receiver.PostAsync($"/api/friends/requests/{request.GetProperty("id").GetInt32()}/accept", null);

            await ShouldBeNoContentAsync(response);
        }

        [Fact]
        public async Task Rejecting_a_request_returns_204()
        {
            var (_, receiver, request) = await SendRequestAsync();

            var response = await receiver.PostAsync($"/api/friends/requests/{request.GetProperty("id").GetInt32()}/reject", null);

            await ShouldBeNoContentAsync(response);
        }

        [Fact]
        public async Task Requester_accepting_own_request_returns_400_problem_details()
        {
            var (requester, _, request) = await SendRequestAsync();

            var response = await requester.PostAsync($"/api/friends/requests/{request.GetProperty("id").GetInt32()}/accept", null);

            await ShouldBeProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Requester_rejecting_own_request_returns_400_problem_details()
        {
            var (requester, _, request) = await SendRequestAsync();

            var response = await requester.PostAsync($"/api/friends/requests/{request.GetProperty("id").GetInt32()}/reject", null);

            await ShouldBeProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Register_returns_204()
        {
            var client = _factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/register", new
            {
                name = "New User",
                email = "new@example.test",
                password = "Test!Pass123",
                birthDate = "1990-01-01"
            });

            await ShouldBeNoContentAsync(response);
        }

        [Fact]
        public async Task Login_with_unknown_email_returns_401_problem_details()
        {
            var client = _factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "nobody@example.test",
                password = "Test!Pass123"
            });

            await ShouldBeProblemDetailsAsync(response, HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Login_with_wrong_password_returns_401_problem_details()
        {
            await _factory.CreateUserAsync("user@example.test");
            var client = _factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "user@example.test",
                password = "Wrong!Pass123"
            });

            await ShouldBeProblemDetailsAsync(response, HttpStatusCode.Unauthorized);
        }
    }
}
