namespace BirthdayApp.Exceptions
{
    /// <summary>The request conflicts with the current state (already done, already exists). Mapped to 409.</summary>
    public class ConflictException : Exception
    {
        public ConflictException(string message) : base(message)
        {
        }
    }
}
