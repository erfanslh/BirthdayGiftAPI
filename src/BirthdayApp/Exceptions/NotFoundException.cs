namespace BirthdayApp.Exceptions
{
    /// <summary>The requested resource does not exist (or is not visible to the user). Mapped to 404.</summary>
    public class NotFoundException : Exception
    {
        public NotFoundException(string message) : base(message)
        {
        }
    }
}
