namespace BirthdayApp.Exceptions
{
    /// <summary>
    /// The input was rejected with one or more errors per key (e.g. Identity's "DuplicateUserName").
    /// Mapped to 400 ValidationProblemDetails with the errors in "errors".
    /// </summary>
    public class ValidationFailedException : Exception
    {
        public ValidationFailedException(IDictionary<string, string[]> errors)
            : base("One or more validation errors occurred.")
        {
            Errors = errors;
        }

        public IDictionary<string, string[]> Errors { get; }
    }
}
