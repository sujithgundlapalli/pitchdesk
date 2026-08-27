using Ganss.Xss;

namespace PitchDesk.Api.Services;

public interface IBodySanitizer
{
    string Clean(string? html);
}

/// <summary>
/// Template bodies are authored in a rich text editor and then emailed, so they are
/// sanitised on the way in and again on the way out.
/// </summary>
public sealed class BodySanitizer : IBodySanitizer
{
    private readonly HtmlSanitizer _sanitizer;

    public BodySanitizer()
    {
        _sanitizer = new HtmlSanitizer();

        _sanitizer.AllowedTags.Clear();
        foreach (var tag in new[]
                 {
                     "p", "br", "div", "span", "strong", "b", "em", "i", "u", "s",
                     "ul", "ol", "li", "a", "h1", "h2", "h3", "h4", "blockquote",
                     "code", "pre", "hr", "table", "thead", "tbody", "tr", "td", "th"
                 })
        {
            _sanitizer.AllowedTags.Add(tag);
        }

        _sanitizer.AllowedAttributes.Clear();
        foreach (var attr in new[] { "href", "title", "target", "rel", "style", "colspan", "rowspan" })
        {
            _sanitizer.AllowedAttributes.Add(attr);
        }

        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedSchemes.Add("http");
        _sanitizer.AllowedSchemes.Add("https");
        _sanitizer.AllowedSchemes.Add("mailto");

        _sanitizer.AllowedCssProperties.Clear();
        foreach (var css in new[] { "color", "background-color", "font-weight", "font-style", "text-align", "text-decoration" })
        {
            _sanitizer.AllowedCssProperties.Add(css);
        }

        // Anything opened in a new tab should not be able to reach back at us.
        _sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is AngleSharp.Html.Dom.IHtmlAnchorElement anchor &&
                anchor.GetAttribute("target") == "_blank")
            {
                anchor.SetAttribute("rel", "noopener noreferrer");
            }
        };
    }

    public string Clean(string? html) =>
        string.IsNullOrWhiteSpace(html) ? string.Empty : _sanitizer.Sanitize(html);
}
