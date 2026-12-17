namespace BirthdayApp.Exceptions
{
    /// <summary>The user is logged in but not allowed to do this. Mapped to 403.</summary>
    public class ForbiddenException : Exception
    {
        public ForbiddenException(string message) : base(message)
        {
        }
    }
}
