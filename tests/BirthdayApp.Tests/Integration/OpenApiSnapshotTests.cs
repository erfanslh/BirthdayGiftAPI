using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// openapi/swagger.json in the repository must match what the API really serves, so clients that
    /// generate code from the file never drift from the API. After a deliberate API change, refresh it with
    /// UPDATE_OPENAPI=1 dotnet test --filter OpenApiSnapshotTests, and commit the new file with the change.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class OpenApiSnapshotTests : IAsyncLifetime
    {
        private const string UpdateVariable = "UPDATE_OPENAPI";

        private static readonly JsonSerializerOptions Indented = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly BirthdayApiFactory _factory;

        public OpenApiSnapshotTests(PostgresFixture database)
        {
            _factory = new BirthdayApiFactory(database);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        // The solution root holds openapi/; walk up from the test output folder to find it.
        private static string SnapshotPath()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BirthdayApp.sln")))
            {
                directory = directory.Parent;
            }
            return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("BirthdayApp.sln not found."),
                "openapi", "swagger.json");
        }

        // Same text on every machine: indented, "\n" line endings, a final newline.
        private static string Normalize(string json) =>
            JsonNode.Parse(json)!.ToJsonString(Indented).ReplaceLineEndings("\n") + "\n";

        [Fact]
        public async Task Committed_swagger_json_matches_the_api()
        {
            var live = Normalize(await _factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json"));
            var path = SnapshotPath();

            if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, live);
            }

            File.Exists(path).Should().BeTrue($"{path} is missing; create it with {UpdateVariable}=1");
            var committed = (await File.ReadAllTextAsync(path)).ReplaceLineEndings("\n");
            committed.Should().Be(live,
                $"the API contract changed; if that is intended, run {UpdateVariable}=1 dotnet test --filter OpenApiSnapshotTests and commit openapi/swagger.json");
        }
    }
}
