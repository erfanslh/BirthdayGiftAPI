namespace BirthdayApp.Services
{
    public interface IEmailSender
    {
        Task SendAsync(string toAddress, string toName, EmailContent content, CancellationToken cancellationToken = default);
    }
}
