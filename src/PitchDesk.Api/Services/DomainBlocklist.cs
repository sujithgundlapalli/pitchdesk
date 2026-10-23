namespace PitchDesk.Api.Services;

/// <summary>
/// Normalising and matching for the per-user blocked-domain list.
///
/// Kept as pure functions with no database dependency so the same rules run in the
/// preflight check and in the send guard. Two implementations of "is this blocked"
/// would eventually disagree, and the one that mattered would be the lenient one.
/// </summary>
public static class DomainBlocklist
{
    /// <summary>
    /// Turns something a person typed into a storable domain, or null if it could not
    /// plausibly be one.
    ///
    /// Forgiving on input because the realistic paste is not a bare domain: it is a whole
    /// address copied out of a mail client, or a careers URL out of the address bar.
    /// Rejecting those and making the user retype the middle of them would be petty.
    /// </summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var value = raw.Trim().ToLowerInvariant();

        // "https://acme.com/careers" -> "acme.com/careers"
        var scheme = value.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) value = value[(scheme + 3)..];

        // "acme.com/careers" -> "acme.com"
        var slash = value.IndexOf('/');
        if (slash >= 0) value = value[..slash];

        // "someone@acme.com" and "@acme.com" both mean the domain.
        var at = value.LastIndexOf('@');
        if (at >= 0) value = value[(at + 1)..];

        // "acme.com:443" -> "acme.com"
        var colon = value.IndexOf(':');
        if (colon >= 0) value = value[..colon];

        value = value.Trim().Trim('.');

        return IsPlausibleDomain(value) ? value : null;
    }

    /// <summary>
    /// The domain that blocks this address, or null if nothing does.
    ///
    /// Matching is on a label boundary: "acme.com" blocks "acme.com" and
    /// "careers.acme.com", and deliberately does not block "notacme.com". A plain
    /// EndsWith would block the third one too.
    /// </summary>
    public static string? MatchFor(string address, IReadOnlyCollection<string> blocked)
    {
        if (blocked.Count == 0 || string.IsNullOrWhiteSpace(address)) return null;

        var at = address.LastIndexOf('@');
        if (at < 0 || at == address.Length - 1) return null;

        var host = address[(at + 1)..].Trim().Trim('.').ToLowerInvariant();
        if (host.Length == 0) return null;

        foreach (var domain in blocked)
        {
            if (host.Equals(domain, StringComparison.Ordinal)) return domain;
            if (host.EndsWith('.' + domain, StringComparison.Ordinal)) return domain;
        }

        return null;
    }

    /// <summary>
    /// Shape only. Whether the domain resolves is not our business - people block
    /// companies that are about to stop existing, and a DNS lookup here would be a
    /// network call on a settings form.
    /// </summary>
    private static bool IsPlausibleDomain(string value)
    {
        if (value.Length is 0 or > 253) return false;
        if (!value.Contains('.')) return false;

        foreach (var label in value.Split('.'))
        {
            if (label.Length is 0 or > 63) return false;
            if (label[0] == '-' || label[^1] == '-') return false;

            foreach (var c in label)
            {
                var allowed = c is >= 'a' and <= 'z' or >= '0' and <= '9' || c == '-';
                if (!allowed) return false;
            }
        }

        return true;
    }
}
