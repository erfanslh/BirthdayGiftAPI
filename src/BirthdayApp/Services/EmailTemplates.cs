using System.Net;

namespace BirthdayApp.Services
{
    public static class EmailTemplates
    {
        private const string AppName = "Birthday App";

        /// <summary>
        /// A greeting, the paragraphs and a footer, as HTML and as plain text.
        /// Every value is HTML-encoded in the HTML body, so user input (e.g. a name) can't inject markup.
        /// </summary>
        public static EmailContent Simple(string subject, string recipientName, params string[] paragraphs)
        {
            var html = $"""
                <!DOCTYPE html>
                <html>
                <body style="font-family: Arial, sans-serif; color: #222;">
                <h2>{WebUtility.HtmlEncode(AppName)}</h2>
                <p>Hi {WebUtility.HtmlEncode(recipientName)},</p>
                {string.Join("\n", paragraphs.Select(p => $"<p>{WebUtility.HtmlEncode(p)}</p>"))}
                <p style="color: #888; font-size: 12px;">This email was sent by {AppName}.</p>
                </body>
                </html>
                """;

            var text = string.Join("\n\n",
                [$"Hi {recipientName},", .. paragraphs, $"This email was sent by {AppName}."]);

            return new EmailContent(subject, html, text);
        }
    }
}
