namespace PitchDesk.Api.Contracts;

// ---------- me ----------
public record MeResponse(Guid Id, string Email, string DisplayName, bool IsAdmin);

// ---------- profiles ----------
public record ProfileResponse(
    Guid Id,
    string Name,
    bool IsDefault,
    int TemplateCount,
    bool HasResume,
    string? ResumeFileName,
    int? ResumeSizeBytes,
    DateTimeOffset? ResumeUpdatedUtc);

public record ProfileRequest(string Name);

// ---------- templates ----------
public record TemplateResponse(
    Guid Id,
    Guid ProfileId,
    string ProfileName,
    string Name,
    string Subject,
    string BodyHtml,
    bool IsDefault,
    DateTimeOffset UpdatedUtc);

public record TemplateRequest(string Name, string Subject, string BodyHtml, bool IsDefault);

// ---------- email accounts ----------
public record EmailAccountResponse(
    Guid Id,
    string EmailAddress,
    string DisplayName,
    string SmtpHost,
    int SmtpPort,
    bool UseStartTls,
    string SmtpUsername,
    bool IsDefault,
    DateTimeOffset? LastVerifiedUtc);

public record EmailAccountRequest(
    string EmailAddress,
    string DisplayName,
    string? SmtpHost,
    int? SmtpPort,
    bool? UseStartTls,
    string? SmtpUsername,
    // AppPassword: null on update means "keep the stored password".
    string? AppPassword,
    bool IsDefault);

// ---------- sending ----------
public record SendRequest(
    Guid EmailAccountId,
    Guid ProfileId,
    Guid? TemplateId,
    string To,
    string? Cc,
    string? Bcc,
    string Subject,
    string BodyHtml,
    bool AttachResume,
    bool ConfirmedDuplicates,
    // Set on a follow-up: attribution is explicit, never inferred from the address.
    Guid? PositionId,
    // Set on a first tracked send.
    bool NeedsFollowUp,
    string? PositionName);

public record SendPreflightRequest(Guid EmailAccountId, string To, string? Cc, string? Bcc);

public record SendPreflightResponse(
    IReadOnlyList<string> ValidAddresses,
    IReadOnlyList<string> InvalidAddresses,
    IReadOnlyList<DuplicateHit> Duplicates,
    IReadOnlyList<BlockedHit> Blocked,
    int RecipientCount,
    int SentInLast24Hours,
    int DailyCap,
    bool OverCap);

public record DuplicateHit(string Address, DateTimeOffset LastSentUtc, string ProfileName);

/// <summary>A recipient that falls under a blocked domain, and the entry that caught it.</summary>
public record BlockedHit(string Address, string Domain);

public record SendFailure(string Address, string Error);

public record SendResponse(
    int Sent,
    int Failed,
    bool HadResume,
    IReadOnlyList<SendFailure> Failures);

// ---------- history ----------
public record HistoryItem(
    Guid Id,
    DateTimeOffset SentUtc,
    string FromAddress,
    string ProfileName,
    string TemplateName,
    string ToAddresses,
    string? CcAddresses,
    string? BccAddresses,
    int RecipientCount,
    string Subject,
    bool WasEdited,
    bool HadResume,
    string Status,
    string? ErrorMessage);

public record HistoryPage(IReadOnlyList<HistoryItem> Items, int Total, int Page, int PageSize);

// ---------- access requests ----------
public record AccessRequestSubmission(string Email, string? Note, string? Website);

public record AccessRequestResponse(
    Guid Id,
    string Email,
    string? Note,
    string Status,
    DateTimeOffset RequestedUtc,
    DateTimeOffset? HandledUtc,
    string? HandledBy);

public record AccessRequestDecision(string Status);

// ---------- admin ----------
public record AdminUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsActive,
    bool IsAdmin,
    int ProfileCount,
    int SentCount,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? LastLoginUtc);

public record AdminUserUpdate(bool IsActive);

// ---------- positions ----------
public record PositionResponse(
    Guid Id,
    string Name,
    string RecruiterEmail,
    Guid? ProfileId,
    string? ProfileName,
    string Status,
    int EmailCount,
    DateTimeOffset? FirstContactedUtc,
    DateTimeOffset? LastContactedUtc,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? ClosedUtc,
    string? ClosingNote);

public record PositionEmail(
    Guid Id,
    DateTimeOffset SentUtc,
    string Subject,
    string TemplateName,
    string Status,
    string? ErrorMessage,
    bool WasEdited,
    bool HadResume);

public record ClosePositionRequest(string? Note);

public record RenamePositionRequest(string Name);

// ---------- blocked domains ----------
public record BlockedDomainResponse(Guid Id, string Domain, string? Note, DateTimeOffset CreatedUtc);

/// <summary>
/// Domains is a free-text paste: commas, semicolons or newlines, the same shapes
/// AddressList accepts, because that is how a list arrives.
/// </summary>
public record BlockedDomainRequest(string Domains, string? Note);

public record BlockedDomainAddResult(
    IReadOnlyList<BlockedDomainResponse> Added,
    IReadOnlyList<string> AlreadyBlocked,
    IReadOnlyList<string> Rejected);
