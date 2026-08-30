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
    DateTime? ResumeUpdatedUtc,
    DateTime CreatedUtc);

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
    DateTime UpdatedUtc);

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
    DateTime? LastVerifiedUtc);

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
    int RecipientCount,
    int SentInLast24Hours,
    int DailyCap,
    bool OverCap);

public record DuplicateHit(string Address, DateTime LastSentUtc, string ProfileName);

public record SendFailure(string Address, string Error);

public record SendResponse(
    int Sent,
    int Failed,
    bool HadResume,
    IReadOnlyList<SendFailure> Failures);

// ---------- history ----------
public record HistoryItem(
    Guid Id,
    DateTime SentUtc,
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
    DateTime RequestedUtc,
    DateTime? HandledUtc,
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
    DateTime CreatedUtc,
    DateTime? LastLoginUtc);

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
    DateTime? FirstContactedUtc,
    DateTime? LastContactedUtc,
    DateTime CreatedUtc,
    DateTime? ClosedUtc,
    string? ClosingNote);

public record PositionEmail(
    Guid Id,
    DateTime SentUtc,
    string Subject,
    string TemplateName,
    string Status,
    string? ErrorMessage,
    bool WasEdited,
    bool HadResume);

public record ClosePositionRequest(string? Note);

public record RenamePositionRequest(string Name);
