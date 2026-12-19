using System.Text.Json;
using AwesomeAssertions;
using BirthdayApp.Exceptions;
using BirthdayApp.Middlewares;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BirthdayApp.Tests.Middlewares
{
    public class ExceptionMiddlewareTests
    {
        private const string InternalMessage = "Npgsql connection to 10.0.0.5 failed for user admin";

        public static TheoryData<Exception, int> KnownExceptions => new()
        {
            { new NotFoundException("Wish 12 was not found."), StatusCodes.Status404NotFound },
            { new ForbiddenException("You can't do that."), StatusCodes.Status403Forbidden },
            { new ConflictException("Already done."), StatusCodes.Status409Conflict },
            { new BadRequestException("Bad input."), StatusCodes.Status400BadRequest },
            { new UnauthorizedException("Invalid Email/Password"), StatusCodes.Status401Unauthorized },
        };

        private static async Task<(HttpContext Context, JsonElement Body)> InvokeWithAsync(Exception exception)
        {
            var services = new ServiceCollection()
                .AddLogging()
                .AddProblemDetails()
                .BuildServiceProvider();

            var context = new DefaultHttpContext
            {
                RequestServices = services,
                Response = { Body = new MemoryStream() }
            };
            context.Request.Path = "/api/test";

            var middleware = new ExceptionMiddleware(_ => throw exception, NullLogger<ExceptionMiddleware>.Instance);

            await middleware.InvokeAsync(context);

            context.Response.Body.Position = 0;
            var body = await JsonDocument.ParseAsync(context.Response.Body);
            return (context, body.RootElement);
        }

        [Theory]
        [MemberData(nameof(KnownExceptions))]
        public async Task Known_exception_returns_its_status_code_as_problem_details(Exception exception, int expectedStatus)
        {
            var (context, body) = await InvokeWithAsync(exception);

            context.Response.StatusCode.Should().Be(expectedStatus);
            context.Response.ContentType.Should().StartWith("application/problem+json");
            body.GetProperty("status").GetInt32().Should().Be(expectedStatus);
            body.GetProperty("detail").GetString().Should().Be(exception.Message);
            body.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        }

        [Fact]
        public async Task Validation_failure_returns_400_validation_problem_with_the_errors()
        {
            var errors = new Dictionary<string, string[]> { ["DuplicateUserName"] = ["Taken."] };

            var (context, body) = await InvokeWithAsync(new ValidationFailedException(errors));

            context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
            context.Response.ContentType.Should().StartWith("application/problem+json");
            body.GetProperty("title").GetString().Should().Be("One or more validation errors occurred.");
            body.GetProperty("errors").GetProperty("DuplicateUserName")[0].GetString().Should().Be("Taken.");
        }

        [Fact]
        public async Task Unknown_exception_returns_500_without_the_internal_message()
        {
            var (context, body) = await InvokeWithAsync(new InvalidOperationException(InternalMessage));

            context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
            context.Response.ContentType.Should().StartWith("application/problem+json");
            body.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status500InternalServerError);
            body.GetRawText().Should().NotContain(InternalMessage);
        }

        [Fact]
        public async Task Unique_violation_from_the_database_returns_409_without_internal_details()
        {
            var postgres = new Npgsql.PostgresException(InternalMessage, "ERROR", "ERROR", Npgsql.PostgresErrorCodes.UniqueViolation);
            var exception = new Microsoft.EntityFrameworkCore.DbUpdateException("save failed", postgres);

            var (context, body) = await InvokeWithAsync(exception);

            context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
            context.Response.ContentType.Should().StartWith("application/problem+json");
            body.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status409Conflict);
            body.GetRawText().Should().NotContain(InternalMessage);
        }

        [Fact]
        public async Task Other_database_errors_stay_500()
        {
            var postgres = new Npgsql.PostgresException(InternalMessage, "ERROR", "ERROR", Npgsql.PostgresErrorCodes.ForeignKeyViolation);
            var exception = new Microsoft.EntityFrameworkCore.DbUpdateException("save failed", postgres);

            var (context, _) = await InvokeWithAsync(exception);

            context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        }

        [Fact]
        public async Task Plain_exception_is_treated_as_unknown()
        {
            var (context, body) = await InvokeWithAsync(new Exception(InternalMessage));

            context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
            body.GetRawText().Should().NotContain(InternalMessage);
        }
    }
}
