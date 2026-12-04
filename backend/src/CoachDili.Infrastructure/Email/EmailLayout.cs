using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using CoachDili.Domain.Common;

namespace CoachDili.Infrastructure.Email;

internal sealed record EmailButton(string Text, Uri Url);

/// <summary>
/// The shared frame of all emails: a simple, inline-styled HTML version and a plain-text version with the same content.
/// Every text passed in is plain text and gets HTML-encoded here.
/// </summary>
internal static class EmailLayout
{
    // Keeps umlauts readable instead of turning them into numeric entities; markup characters are still encoded.
    private static readonly HtmlEncoder _encoder = HtmlEncoder.Create(UnicodeRanges.All);

    public static EmailContent Compose(
        Language language,
        string subject,
        IReadOnlyList<string> paragraphs,
        EmailButton? button = null)
    {
        var footer = language switch
        {
            Language.En => "This email was sent automatically. Please do not reply to it.",
            _ => "Diese E-Mail wurde automatisch versendet. Bitte antworte nicht darauf.",
        };

        return new EmailContent(subject, Html(language, subject, paragraphs, button, footer), Text(paragraphs, button, footer));
    }

    private static string Html(Language language, string subject, IReadOnlyList<string> paragraphs, EmailButton? button, string footer)
    {
        var html = new StringBuilder()
            .Append("<!doctype html><html lang=\"").Append(language == Language.En ? "en" : "de").Append("\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>").Append(Encode(subject)).Append("</title></head>")
            .Append("<body style=\"margin:0;padding:24px 16px;background:#f4f4f5;font-family:Arial,Helvetica,sans-serif;color:#18181b;\">")
            .Append("<div style=\"max-width:560px;margin:0 auto;background:#ffffff;border-radius:8px;padding:24px;\">");

        foreach (var paragraph in paragraphs)
        {
            html.Append("<p style=\"margin:0 0 16px;font-size:16px;line-height:1.5;\">").Append(Encode(paragraph)).Append("</p>");
        }

        if (button is not null)
        {
            var url = Encode(button.Url.AbsoluteUri);
            html.Append("<p style=\"margin:24px 0;\"><a href=\"").Append(url)
                .Append("\" style=\"display:inline-block;padding:12px 20px;background:#18181b;color:#ffffff;text-decoration:none;border-radius:6px;font-size:16px;\">")
                .Append(Encode(button.Text)).Append("</a></p>")
                .Append("<p style=\"margin:0 0 16px;font-size:13px;line-height:1.5;color:#52525b;word-break:break-all;\">").Append(url).Append("</p>");
        }

        return html
            .Append("<p style=\"margin:24px 0 0;font-size:12px;color:#71717a;\">").Append(Encode(footer)).Append("</p>")
            .Append("</div></body></html>")
            .ToString();
    }

    private static string Text(IReadOnlyList<string> paragraphs, EmailButton? button, string footer)
    {
        var text = new StringBuilder();
        foreach (var paragraph in paragraphs)
        {
            text.Append(paragraph).Append("\n\n");
        }

        if (button is not null)
        {
            text.Append(button.Text).Append(":\n").Append(button.Url.AbsoluteUri).Append("\n\n");
        }

        return text.Append("-- \n").Append(footer).Append('\n').ToString();
    }

    private static string Encode(string value) => _encoder.Encode(value);
}
