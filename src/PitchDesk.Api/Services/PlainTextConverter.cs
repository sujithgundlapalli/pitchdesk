using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace PitchDesk.Api.Services;

public interface IPlainTextConverter
{
    string FromHtml(string? html);
}

/// <summary>
/// Produces the plain-text half of a multipart/alternative message.
///
/// This is not cosmetic. SpamAssassin's MIME_HTML_ONLY rule adds +0.7 to the spam
/// score of an HTML-only message, and the text part has to be a genuine rendering of
/// the same content - an empty or placeholder part scores worse than none at all.
/// </summary>
public sealed class PlainTextConverter : IPlainTextConverter
{
    private static readonly HtmlParser Parser = new();

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "P", "DIV", "H1", "H2", "H3", "H4", "H5", "H6",
        "UL", "OL", "LI", "BLOCKQUOTE", "PRE", "TABLE", "TR", "HR"
    };

    private static readonly HashSet<string> SkipTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "SCRIPT", "STYLE", "HEAD", "TITLE"
    };

    public string FromHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        var document = Parser.ParseDocument(html);
        var buffer = new StringBuilder();

        Walk(document.Body, buffer);

        return Tidy(buffer.ToString());
    }

    private static void Walk(INode? node, StringBuilder buffer)
    {
        if (node is null) return;

        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText text:
                    if (!string.IsNullOrWhiteSpace(text.Data))
                        buffer.Append(CollapseWhitespace(text.Data));
                    break;

                case IElement element:
                    var tag = element.TagName;

                    if (SkipTags.Contains(tag)) break;

                    if (string.Equals(tag, "BR", StringComparison.OrdinalIgnoreCase))
                    {
                        buffer.Append('\n');
                        break;
                    }

                    var isBlock = BlockTags.Contains(tag);
                    if (isBlock) buffer.Append('\n');
                    if (string.Equals(tag, "LI", StringComparison.OrdinalIgnoreCase)) buffer.Append("- ");

                    if (element is IHtmlAnchorElement anchor)
                    {
                        var start = buffer.Length;
                        Walk(anchor, buffer);

                        // Keep the destination visible - a bare "click here" is useless in text,
                        // and a link whose text already is the URL should not be repeated.
                        var linkText = buffer.ToString(start, buffer.Length - start).Trim();
                        var href = anchor.GetAttribute("href");

                        if (!string.IsNullOrWhiteSpace(href) &&
                            !href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(linkText, href, StringComparison.OrdinalIgnoreCase))
                        {
                            buffer.Append(" (").Append(href).Append(')');
                        }
                    }
                    else
                    {
                        Walk(element, buffer);
                    }

                    if (isBlock) buffer.Append('\n');
                    break;
            }
        }
    }

    private static string CollapseWhitespace(string value)
    {
        var buffer = new StringBuilder(value.Length);
        var previousWasSpace = false;

        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character))
            {
                if (!previousWasSpace) buffer.Append(' ');
                previousWasSpace = true;
            }
            else
            {
                buffer.Append(character);
                previousWasSpace = false;
            }
        }

        return buffer.ToString();
    }

    /// <summary>Trims each line and allows at most one blank line in a row.</summary>
    private static string Tidy(string value)
    {
        var lines = value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var output = new List<string>(lines.Length);
        var blankRun = 0;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (trimmed.Length == 0)
            {
                blankRun++;
                if (blankRun > 1) continue;
            }
            else
            {
                blankRun = 0;
            }

            output.Add(trimmed);
        }

        return string.Join("\n", output).Trim();
    }
}
