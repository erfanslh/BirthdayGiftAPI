using BirthdayApp.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BirthdayApp.Middlewares
{
    /// <summary>
    /// Turns exceptions into ProblemDetails responses: known exception types get their status code
    /// and message; anything else becomes a generic 500 so internal details never reach the client.
    /// </summary>
    public class ExceptionMiddleware
    {
        private const string GenericErrorMessage = "An unexpected error occurred.";

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            try
            {
                await _next(httpContext);
            }
            catch (Exception ex)
            {
                if (httpContext.Response.HasStarted)
                {
                    _logger.LogError(ex, "Unhandled exception after the response started for {Method} {Path}",
                        httpContext.Request.Method, httpContext.Request.Path);
                    throw;
                }

                var translated = Translate(ex);
                if (!ReferenceEquals(translated, ex))
                {
                    _logger.LogWarning(ex, "Unique constraint violation for {Method} {Path}",
                        httpContext.Request.Method, httpContext.Request.Path);
                }

                await WriteProblemDetailsAsync(httpContext, translated);
            }
        }

        private async Task WriteProblemDetailsAsync(HttpContext httpContext, Exception exception)
        {
            var statusCode = MapStatusCode(exception);
            var isKnown = statusCode != StatusCodes.Status500InternalServerError;

            if (isKnown)
            {
                _logger.LogInformation("Request {Method} {Path} failed with {StatusCode}: {Message}",
                    httpContext.Request.Method, httpContext.Request.Path, statusCode, exception.Message);
            }
            else
            {
                _logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
            }

            httpContext.Response.Clear();
            httpContext.Response.StatusCode = statusCode;

            var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = CreateProblemDetails(exception, statusCode, isKnown, httpContext.Request.Path)
            });
        }

        private static ProblemDetails CreateProblemDetails(Exception exception, int statusCode, bool isKnown, string path)
        {
            if (exception is ValidationFailedException validation)
            {
                // Same shape as MVC's ValidationProblem. The errors go into Extensions because the MVC
                // writer rebuilds a plain ProblemDetails and drops subclass fields such as Errors.
                return new ProblemDetails
                {
                    Status = statusCode,
                    Title = validation.Message,
                    Instance = path,
                    Extensions = { ["errors"] = validation.Errors }
                };
            }

            return new ProblemDetails
            {
                Status = statusCode,
                Detail = isKnown ? exception.Message : GenericErrorMessage,
                Instance = path
            };
        }

        // A unique constraint can still be hit when two requests race past the service checks;
        // that is a conflict for the client, not a server error. The database message stays in the log.
        private static Exception Translate(Exception exception) =>
            exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                ? new ConflictException("The change conflicts with existing data.")
                : exception;

        private static int MapStatusCode(Exception exception) => exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ForbiddenException => StatusCodes.Status403Forbidden,
            ConflictException => StatusCodes.Status409Conflict,
            BadRequestException => StatusCodes.Status400BadRequest,
            ValidationFailedException => StatusCodes.Status400BadRequest,
            UnauthorizedException => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status500InternalServerError
        };
    }
}
