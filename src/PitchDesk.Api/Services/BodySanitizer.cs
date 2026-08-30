using AngleSharp.Html.Parser;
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
        foreach (var css in new[]
                 {
                     "color", "background-color", "font-weight", "font-style",
                     "text-align", "text-decoration",
                     // The editor's size control emits these.
                     "font-size", "font-family", "line-height"
                 })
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

    private static readonly HtmlParser Parser = new();

    public string Clean(string? html) =>
        string.IsNullOrWhiteSpace(html) ? string.Empty : PreserveBlankLines(_sanitizer.Sanitize(html));

    /// <summary>
    /// The editor shows an empty paragraph as a blank line, but that is a ProseMirror
    /// editing placeholder which never reaches the exported HTML. What actually ships is
    /// &lt;p&gt;&lt;/p&gt; - an empty block with zero height, which every mail client
    /// collapses to nothing, so deliberate spacing silently disappears.
    ///
    /// Giving each empty block a &lt;br&gt; restores the line height, which is what mail
    /// clients do with their own composers.
    /// </summary>
    private static string PreserveBlankLines(string html)
    {
        var document = Parser.ParseDocument(html);
        if (document.Body is null) return html;

        foreach (var element in document.Body.QuerySelectorAll("p, div").ToArray())
        {
            if (element.ChildElementCount == 0 && string.IsNullOrWhiteSpace(element.TextContent))
            {
                element.AppendChild(document.CreateElement("br"));
            }
        }

        return document.Body.InnerHtml;
    }
}
