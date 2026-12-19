namespace BirthdayApp.Exceptions
{
    /// <summary>The caller could not be authenticated (e.g. wrong email or password). Mapped to 401.</summary>
    public class UnauthorizedException : Exception
    {
        public UnauthorizedException(string message) : base(message)
        {
        }
    }
}
