namespace BirthdayApp.Exceptions
{
    /// <summary>The request is invalid in a way input validation cannot catch. Mapped to 400.</summary>
    public class BadRequestException : Exception
    {
        public BadRequestException(string message) : base(message)
        {
        }
    }
}
