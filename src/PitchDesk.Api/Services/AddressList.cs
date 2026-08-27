using MimeKit;

namespace PitchDesk.Api.Services;

public sealed record ParsedAddresses(IReadOnlyList<string> Valid, IReadOnlyList<string> Invalid);

/// <summary>
/// Accepts the way people actually paste addresses: commas, semicolons, newlines, tabs,
/// stray spaces, and duplicates.
/// </summary>
public static class AddressList
{
    private static readonly char[] Separators = [',', ';', '\n', '\r', '\t'];

    public static ParsedAddresses Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new ParsedAddresses([], []);

        var valid = new List<string>();
        var invalid = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var piece in raw.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = piece.Trim().Trim('<', '>').Trim();
            if (candidate.Length == 0) continue;

            if (MailboxAddress.TryParse(candidate, out var mailbox) &&
                !string.IsNullOrWhiteSpace(mailbox.Address) &&
                mailbox.Address.Contains('@'))
            {
                if (seen.Add(mailbox.Address)) valid.Add(mailbox.Address);
            }
            else if (seen.Add(candidate))
            {
                invalid.Add(candidate);
            }
        }

        return new ParsedAddresses(valid, invalid);
    }

    public static string Join(IEnumerable<string> addresses) => string.Join("; ", addresses);

    /// <summary>
    /// Exact membership against a stored, semicolon-joined list. A substring check
    /// would match "a@x.com" inside "ba@x.com".
    /// </summary>
    public static bool ContainsAddress(string? joined, string address)
    {
        if (string.IsNullOrEmpty(joined)) return false;

        foreach (var part in joined.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(part, address, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }
}
