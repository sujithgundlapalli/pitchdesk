namespace PitchDesk.Api.Domain;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The immutable "oid" claim from Entra External ID.</summary>
    public string EntraObjectId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginUtc { get; set; }

    public List<EmailAccount> EmailAccounts { get; set; } = [];
    public List<Profile> Profiles { get; set; } = [];
}

/// <summary>A sender identity. Belongs to the user, not to a profile.</summary>
public class EmailAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string EmailAddress { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public string SmtpUsername { get; set; } = string.Empty;

    /// <summary>AES-256-GCM: nonce (12) ‖ tag (16) ‖ ciphertext. Never leaves the server.</summary>
    public byte[] PasswordCipher { get; set; } = [];

    public bool IsDefault { get; set; }
    public DateTimeOffset? LastVerifiedUtc { get; set; }

    /// <summary>Not surfaced by the API. Kept for forensics.</summary>
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A role you apply for, e.g. "Senior .NET Engineer". Owns one resume and many templates.</summary>
public class Profile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>At most one per user. Preselected on the compose screen.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Not surfaced by the API. Kept for forensics.</summary>
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public ProfileResume? Resume { get; set; }
    public List<Template> Templates { get; set; } = [];
}

/// <summary>Split from Profile so listing profiles never drags the file bytes along.</summary>
public class ProfileResume
{
    public Guid ProfileId { get; set; }
    public Profile? Profile { get; set; }

    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int SizeBytes { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] Content { get; set; } = [];
}

public class Template
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public Profile? Profile { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;
    public bool IsDefault { get; set; }

    /// <summary>Not surfaced by the API. Kept for forensics.</summary>
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public enum PositionStatus : byte
{
    Open = 0,
    Closed = 1
}

/// <summary>
/// One role, offered by one recruiter. Identified by recruiter address plus name, but not
/// uniquely constrained: closing a position and later hearing about the same role again
/// should produce a second, separate conversation rather than reopening the first.
/// </summary>
public class Position
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string RecruiterEmail { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Provenance: the profile it was first pitched from. Not updated afterwards.</summary>
    public Guid? ProfileId { get; set; }
    public Profile? Profile { get; set; }

    public PositionStatus Status { get; set; } = PositionStatus.Open;
    public DateTimeOffset? ClosedUtc { get; set; }
    public string? ClosingNote { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public enum SendStatus : byte
{
    Sent = 1,
    Failed = 2
}

/// <summary>Deliberately lean: recipients, subject and identifiers. No body copy.</summary>
public class SentEmail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public Guid EmailAccountId { get; set; }
    public Guid? ProfileId { get; set; }

    /// <summary>
    /// Which template row produced this, as opposed to the TemplateName snapshot beside it.
    /// The name cannot distinguish two templates that shared one, nor tell you a template was
    /// renamed afterwards. Not surfaced by the API; kept so history stays reconstructable.
    /// </summary>
    public Guid? TemplateId { get; set; }

    /// <summary>Set only when the send was tracked against a position.</summary>
    public Guid? PositionId { get; set; }
    public Position? Position { get; set; }

    /// <summary>The RFC Message-ID actually sent, so follow-ups can thread against it.</summary>
    public string? MessageId { get; set; }

    public string FromAddress { get; set; } = string.Empty;
    public string ProfileName { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;

    public string ToAddresses { get; set; } = string.Empty;
    public string? CcAddresses { get; set; }
    public string? BccAddresses { get; set; }
    public int RecipientCount { get; set; }

    public string Subject { get; set; } = string.Empty;
    public bool WasEdited { get; set; }
    public bool HadResume { get; set; }

    public SendStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset SentUtc { get; set; } = DateTimeOffset.UtcNow;
}

public enum AccessRequestStatus : byte
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public class AccessRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string? Note { get; set; }
    public AccessRequestStatus Status { get; set; } = AccessRequestStatus.Pending;
    public DateTimeOffset RequestedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? HandledUtc { get; set; }
    public string? HandledBy { get; set; }
}

/// <summary>
/// A domain this user will never email again.
///
/// Account-wide by design: it outranks every profile, template, position and sender
/// address. A do-not-contact list that only held for one profile would be worse than
/// none, because you would believe you were covered.
/// </summary>
public class BlockedDomain
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    /// <summary>
    /// Lowercase, no leading "@" or ".". Matches itself and any subdomain, so blocking
    /// "acme.com" also stops "careers.acme.com".
    /// </summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>Why it was blocked. Nothing reads it but the person who wrote it.</summary>
    public string? Note { get; set; }

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
