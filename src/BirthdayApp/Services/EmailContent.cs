namespace BirthdayApp.Services
{
    /// <summary>A ready-to-send email: an HTML body plus a plain-text body for clients that don't show HTML.</summary>
    public sealed record EmailContent(string Subject, string HtmlBody, string TextBody);
}
