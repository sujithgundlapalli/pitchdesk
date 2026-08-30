namespace PitchDesk.Api.Domain;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The immutable "oid" claim from Entra External ID.</summary>
    public string EntraObjectId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginUtc { get; set; }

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
    public DateTime? LastVerifiedUtc { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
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

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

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
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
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
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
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
    public DateTime? ClosedUtc { get; set; }
    public string? ClosingNote { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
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
    public DateTime SentUtc { get; set; } = DateTime.UtcNow;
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
    public DateTime RequestedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? HandledUtc { get; set; }
    public string? HandledBy { get; set; }
}
