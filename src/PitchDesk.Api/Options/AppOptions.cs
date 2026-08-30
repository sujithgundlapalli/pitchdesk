namespace PitchDesk.Api.Options;

public class EntraOptions
{
    public const string Section = "Entra";
    /// <summary>e.g. https://pitchdesk.ciamlogin.com/{tenantId}/v2.0</summary>
    public string Authority { get; set; } = string.Empty;
    /// <summary>The API app registration's client id.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>The single-page-app registration's client id, handed to the browser at runtime.</summary>
    public string SpaClientId { get; set; } = string.Empty;
}

public class AdminOptions
{
    public const string Section = "Admin";
    /// <summary>Semicolon-separated list of email addresses that get the Admin tab.</summary>
    public string Emails { get; set; } = string.Empty;

    public IReadOnlyCollection<string> EmailList =>
        Emails.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool IsAdmin(string? email) =>
        !string.IsNullOrWhiteSpace(email) &&
        EmailList.Any(x => string.Equals(x, email, StringComparison.OrdinalIgnoreCase));
}

public class AdminMailOptions
{
    public const string Section = "AdminMail";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Address { get; set; } = string.Empty;
    public string AppPassword { get; set; } = string.Empty;

    /// <summary>
    /// Gmail shows App Passwords as four space-separated groups. The spaces are cosmetic,
    /// and pasting them verbatim into configuration is the usual cause of
    /// "535 5.7.8 Username and Password not accepted". User-entered passwords are
    /// stripped on the way in; this does the same for the configured one.
    /// </summary>
    public string NormalizedAppPassword => AppPassword.Replace(" ", string.Empty).Trim();

    public string NormalizedAddress => Address.Trim();

    public bool Enabled => !string.IsNullOrWhiteSpace(Address) && !string.IsNullOrWhiteSpace(AppPassword);
}

public class SecurityOptions
{
    public const string Section = "Security";
    /// <summary>Base64 of 32 random bytes. Never rotate casually - see SETUP.md §11.</summary>
    public string EncryptionKey { get; set; } = string.Empty;
}

public class SendOptions
{
    public const string Section = "Send";
    public int DailyRecipientCap { get; set; } = 400;
    public int MaxResumeBytes { get; set; } = 10 * 1024 * 1024;
    public int DuplicateLookbackDays { get; set; } = 30;

    /// <summary>
    /// Each TO recipient gets their own message, so a batch is bounded to keep the
    /// request inside the ingress timeout. At the default pacing, 25 takes about a minute.
    /// </summary>
    public int MaxRecipientsPerSend { get; set; } = 25;

    public int MinSendDelayMs { get; set; } = 1500;
    public int MaxSendDelayMs { get; set; } = 4000;
}
