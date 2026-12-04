using CoachDili.Domain.Common;
using CoachDili.Infrastructure.Email;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Email;

public sealed class EmailLayoutTests
{
    [Fact]
    public void Compose_HtmlEncodesTextInHtmlButKeepsItInPlainText()
    {
        var email = EmailLayout.Compose(Language.De, "Tom & Jerry", ["<b>Hi</b> & bye"]);

        email.Subject.ShouldBe("Tom & Jerry");
        email.HtmlBody.ShouldContain("&lt;b&gt;Hi&lt;/b&gt; &amp; bye");
        email.HtmlBody.ShouldNotContain("<b>Hi</b>");
        email.TextBody.ShouldStartWith("<b>Hi</b> & bye\n\n");
    }

    [Fact]
    public void Compose_WithButton_ContainsTheLinkInBothVersions()
    {
        var url = new Uri("https://coachdili.test/reset?token=a+b&lang=de");

        var email = EmailLayout.Compose(Language.De, "Reset", ["Text"], new EmailButton("Passwort festlegen", url));

        email.HtmlBody.ShouldContain("href=\"https://coachdili.test/reset?token=a&#x2B;b&amp;lang=de\"");
        email.HtmlBody.ShouldContain(">Passwort festlegen</a>");
        email.TextBody.ShouldContain("Passwort festlegen:\nhttps://coachdili.test/reset?token=a+b&lang=de\n");
    }

    [Theory]
    [InlineData(Language.De, "<html lang=\"de\">", "Diese E-Mail wurde automatisch versendet.")]
    [InlineData(Language.En, "<html lang=\"en\">", "This email was sent automatically.")]
    public void Compose_LanguageControlsHtmlLangAndFooter(Language language, string htmlLang, string footer)
    {
        var email = EmailLayout.Compose(language, "Subject", ["Text"]);

        email.HtmlBody.ShouldContain(htmlLang);
        email.HtmlBody.ShouldContain(footer);
        email.TextBody.ShouldContain(footer);
    }
}
