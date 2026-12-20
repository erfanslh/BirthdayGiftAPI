using System.Text.Json.Nodes;
using AwesomeAssertions;

namespace BirthdayApp.Tests.Integration
{
    /// <summary>
    /// swagger.json is the contract every client generates code from (any language),
    /// so every operation must say what it returns, on success and on error.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class OpenApiContractTests : IAsyncLifetime
    {
        private const string Json = "application/json";
        private const string Problem = "application/problem+json";

        private static readonly string[] PublicOperations =
        [
            "POST /api/auth/register",
            "POST /api/auth/login",
            "POST /api/auth/verify",
            "POST /api/auth/resend",
            "POST /api/auth/google",
        ];

        private static readonly string[] RateLimitedOperations =
        [
            "POST /api/auth/register",
            "POST /api/auth/login",
            "POST /api/auth/verify",
            "POST /api/auth/resend",
            "POST /api/auth/google",
            "GET /api/users",
        ];

        private readonly BirthdayApiFactory _factory;
        private JsonObject _spec = null!;

        public OpenApiContractTests(PostgresFixture database)
        {
            _factory = new BirthdayApiFactory(database);
        }

        public async Task InitializeAsync()
        {
            var json = await _factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
            _spec = JsonNode.Parse(json)!.AsObject();
        }

        public async Task DisposeAsync() => await _factory.DisposeAsync();

        private IEnumerable<(string Name, JsonObject Operation)> Operations() =>
            _spec["paths"]!.AsObject().SelectMany(path => path.Value!.AsObject()
                .Select(op => ($"{op.Key.ToUpperInvariant()} {path.Key}", op.Value!.AsObject())));

        private JsonObject Operation(string name) => Operations().Single(o => o.Name == name).Operation;

        private static JsonObject Responses(JsonObject operation) => operation["responses"]!.AsObject();

        private JsonObject Schema(string name) => _spec["components"]!["schemas"]![name]!.AsObject();

        private static string? SchemaRef(JsonObject response, string mediaType) =>
            response["content"]?[mediaType]?["schema"]?["$ref"]?.GetValue<string>();

        private static string[] Required(JsonObject schema) =>
            schema["required"]?.AsArray().Select(x => x!.GetValue<string>()).ToArray() ?? [];

        private static bool IsNullable(JsonObject schema, string property) =>
            schema["properties"]![property]!["nullable"]?.GetValue<bool>() == true;

        #region Every operation

        [Fact]
        public void Every_operation_declares_a_typed_200_or_an_empty_204()
        {
            foreach (var (name, operation) in Operations())
            {
                var responses = Responses(operation);
                var success = responses.Where(r => r.Key.StartsWith('2')).ToList();

                success.Should().ContainSingle(because: $"{name} needs exactly one success response");
                var (status, response) = (success[0].Key, success[0].Value!.AsObject());
                if (status == "204")
                {
                    response["content"].Should().BeNull(because: $"{name} returns no body");
                }
                else
                {
                    status.Should().Be("200", because: name);
                    response["content"]!.AsObject().Select(c => c.Key).Should().Equal([Json], because: name);
                    response["content"]![Json]!["schema"].Should().NotBeNull(because: $"{name} needs a response schema");
                }
            }
        }

        [Fact]
        public void Every_protected_operation_declares_401_without_a_body()
        {
            foreach (var (name, operation) in Operations().Where(o => !PublicOperations.Contains(o.Name)))
            {
                var unauthorized = Responses(operation)["401"];

                unauthorized.Should().NotBeNull(because: $"{name} needs a token");
                unauthorized!["content"].Should().BeNull(because: "the framework's 401 has an empty body");
            }
        }

        [Fact]
        public void Every_error_except_401_is_problem_details()
        {
            foreach (var (name, operation) in Operations())
            {
                foreach (var (status, response) in Responses(operation).Where(r => r.Key[0] is '4' && r.Key != "401"))
                {
                    response!["content"]!.AsObject().Select(c => c.Key).Should().Equal([Problem], because: $"{name} {status}");
                    SchemaRef(response.AsObject(), Problem).Should().BeOneOf(
                        ["#/components/schemas/ProblemDetails", "#/components/schemas/ValidationProblemDetails"],
                        because: $"{name} {status}");
                }
            }
        }

        [Fact]
        public void Request_bodies_are_json_only()
        {
            foreach (var (name, operation) in Operations().Where(o => o.Operation["requestBody"] is not null))
            {
                operation["requestBody"]!["content"]!.AsObject().Select(c => c.Key).Should().Equal([Json], because: name);
            }
        }

        [Fact]
        public void Query_parameters_are_camel_case()
        {
            var names = Operation("GET /api/users")["parameters"]!.AsArray().Select(p => p!["name"]!.GetValue<string>());

            names.Should().Equal("query", "page", "pageSize");
        }

        [Fact]
        public void Rate_limited_operations_declare_429()
        {
            foreach (var name in RateLimitedOperations)
            {
                Responses(Operation(name))["429"].Should().NotBeNull(because: name);
            }
        }

        #endregion

        #region Spot checks

        [Theory]
        [InlineData("POST /api/auth/login")]
        [InlineData("POST /api/auth/verify")]
        [InlineData("POST /api/auth/google")]
        public void Sign_in_operations_return_a_token_dto(string name)
        {
            SchemaRef(Responses(Operation(name))["200"]!.AsObject(), Json).Should().Be("#/components/schemas/TokenDTO");
            Required(Schema("TokenDTO")).Should().Equal("token");
        }

        [Fact]
        public void User_search_returns_a_page_of_search_results()
        {
            var pageRef = SchemaRef(Responses(Operation("GET /api/users"))["200"]!.AsObject(), Json)!;
            var page = Schema(pageRef.Split('/').Last());

            page["properties"]!["items"]!["items"]!["$ref"]!.GetValue<string>()
                .Should().Be("#/components/schemas/UserSearchResultDTO");
            Required(page).Should().BeEquivalentTo("items", "page", "pageSize", "hasMore");
        }

        [Fact]
        public void Enums_are_strings_with_their_names()
        {
            var relationship = Schema("UserRelationship");

            relationship["type"]!.GetValue<string>().Should().Be("string");
            relationship["enum"]!.AsArray().Select(x => x!.GetValue<string>())
                .Should().Equal("None", "Friends", "RequestSent", "RequestReceived");
        }

        [Fact]
        public void Non_nullable_fields_are_required_and_nullable_ones_say_so()
        {
            var friend = Schema("FriendDTO");

            // Swashbuckle's rule: non-nullable = required, nullable = optional and nullable.
            Required(friend).Should().BeEquivalentTo("id", "firstName", "lastName");
            IsNullable(friend, "firstName").Should().BeFalse();
            IsNullable(friend, "birthDate").Should().BeTrue();
            friend["properties"]!["birthDate"]!["format"]!.GetValue<string>().Should().Be("date");
        }

        [Fact]
        public void An_optional_request_field_is_not_required()
        {
            var addWish = Schema("AddWishItemDTO");

            Required(addWish).Should().Contain("title");
            Required(addWish).Should().NotContain("link");
        }

        [Fact]
        public void Owner_wish_schema_has_no_booking_fields()
        {
            Schema("MyWishDTO")["properties"]!.AsObject().Select(p => p.Key)
                .Should().BeEquivalentTo("id", "title", "description", "link");
        }

        #endregion
    }
}
