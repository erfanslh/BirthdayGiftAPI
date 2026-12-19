using AwesomeAssertions;
using BirthdayApp.Services;

namespace BirthdayApp.Tests.Services
{
    public class EmailTemplatesTests
    {
        [Fact]
        public void Simple_uses_the_subject()
        {
            var email = EmailTemplates.Simple("Welcome", "Ann", "First line.");

            email.Subject.Should().Be("Welcome");
        }

        [Fact]
        public void Simple_greets_the_recipient_and_shows_every_paragraph_in_both_bodies()
        {
            var email = EmailTemplates.Simple("Welcome", "Ann", "First line.", "Second line.");

            foreach (var body in new[] { email.HtmlBody, email.TextBody })
            {
                body.Should().Contain("Hi Ann,").And.Contain("First line.").And.Contain("Second line.");
            }
        }

        [Fact]
        public void Simple_puts_each_paragraph_in_its_own_html_paragraph()
        {
            var email = EmailTemplates.Simple("Welcome", "Ann", "First line.", "Second line.");

            email.HtmlBody.Should().Contain("<p>First line.</p>").And.Contain("<p>Second line.</p>");
        }

        [Fact]
        public void Simple_html_encodes_the_name_and_the_paragraphs()
        {
            var email = EmailTemplates.Simple("Welcome", "<b>Ann</b>", "Tom & <i>Jerry</i>");

            email.HtmlBody.Should().Contain("&lt;b&gt;Ann&lt;/b&gt;").And.Contain("Tom &amp; &lt;i&gt;Jerry&lt;/i&gt;");
            email.HtmlBody.Should().NotContain("<b>Ann</b>").And.NotContain("<i>Jerry</i>");
        }

        [Fact]
        public void Simple_text_body_is_not_encoded_and_has_no_html()
        {
            var email = EmailTemplates.Simple("Welcome", "Tom & Ann", "A < B");

            email.TextBody.Should().Contain("Hi Tom & Ann,").And.Contain("A < B");
            email.TextBody.Should().NotContain("<p>");
        }
    }
}
