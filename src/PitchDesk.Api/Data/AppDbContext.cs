using Microsoft.EntityFrameworkCore;
using PitchDesk.Api.Domain;

namespace PitchDesk.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<EmailAccount> EmailAccounts => Set<EmailAccount>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ProfileResume> ProfileResumes => Set<ProfileResume>();
    public DbSet<Template> Templates => Set<Template>();
    public DbSet<SentEmail> SentEmails => Set<SentEmail>();
    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<BlockedDomain> BlockedDomains => Set<BlockedDomain>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>(e =>
        {
            e.ToTable("AppUsers");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntraObjectId).HasMaxLength(64).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.EntraObjectId).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<EmailAccount>(e =>
        {
            e.ToTable("EmailAccounts");
            e.HasKey(x => x.Id);
            e.Property(x => x.EmailAddress).HasMaxLength(256).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.SmtpHost).HasMaxLength(200).IsRequired();
            e.Property(x => x.SmtpUsername).HasMaxLength(256).IsRequired();
            e.Property(x => x.PasswordCipher).IsRequired();
            e.HasOne(x => x.User).WithMany(u => u.EmailAccounts)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.EmailAddress }).IsUnique();
        });

        b.Entity<Profile>(e =>
        {
            e.ToTable("Profiles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.HasOne(x => x.User).WithMany(u => u.Profiles)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.Name }).IsUnique();
        });

        b.Entity<ProfileResume>(e =>
        {
            e.ToTable("ProfileResumes");
            e.HasKey(x => x.ProfileId);
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            e.Property(x => x.Content).IsRequired();
            e.HasOne(x => x.Profile).WithOne(p => p.Resume)
                .HasForeignKey<ProfileResume>(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Template>(e =>
        {
            e.ToTable("Templates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            e.Property(x => x.BodyHtml).IsRequired();
            e.HasOne(x => x.Profile).WithMany(p => p.Templates)
                .HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProfileId, x.Name }).IsUnique();
        });

        b.Entity<SentEmail>(e =>
        {
            e.ToTable("SentEmails");
            e.HasKey(x => x.Id);
            e.Property(x => x.FromAddress).HasMaxLength(256).IsRequired();
            e.Property(x => x.ProfileName).HasMaxLength(120).IsRequired();
            e.Property(x => x.TemplateName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            e.Property(x => x.ErrorMessage).HasMaxLength(1000);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.MessageId).HasMaxLength(300);

            // Emails survive the position being deleted; they are the record of what happened.
            // NO ACTION in the database for the same multiple-cascade-path reason as above.
            // Nothing in the app deletes a Position - closing is the only end state - so this
            // is only reachable by deleting rows by hand.
            e.HasOne(x => x.Position).WithMany()
                .HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.ClientSetNull);

            e.HasIndex(x => new { x.UserId, x.SentUtc });
            e.HasIndex(x => new { x.EmailAccountId, x.SentUtc });
            e.HasIndex(x => new { x.PositionId, x.SentUtc });
        });

        b.Entity<Position>(e =>
        {
            e.ToTable("Positions");
            e.HasKey(x => x.Id);
            e.Property(x => x.RecruiterEmail).HasMaxLength(256).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ClosingNote).HasMaxLength(500);

            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

            // Deleting a profile must not take its positions with it - the conversation
            // outlives the pitch it came from.
            //
            // SET NULL is not available here: AppUsers already cascades to both Positions and
            // Profiles, so a second route from AppUsers -> Profiles -> Positions gives SQL
            // Server multiple cascade paths and it rejects the constraint (error 1785).
            // ClientSetNull means NO ACTION in the database; ProfileEndpoints detaches the
            // positions explicitly before deleting a profile.
            e.HasOne(x => x.Profile).WithMany()
                .HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.ClientSetNull);

            e.HasIndex(x => new { x.UserId, x.Status });
            e.HasIndex(x => new { x.UserId, x.RecruiterEmail });
        });

        b.Entity<BlockedDomain>(e =>
        {
            e.ToTable("BlockedDomains");
            e.HasKey(x => x.Id);
            // 253 is the longest a fully qualified domain name can be.
            e.Property(x => x.Domain).HasMaxLength(253).IsRequired();
            e.Property(x => x.Note).HasMaxLength(300);

            // Only one route from AppUsers to here, so an ordinary cascade is safe -
            // unlike Positions, which needed ClientSetNull to avoid error 1785.
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new { x.UserId, x.Domain }).IsUnique();
        });

        b.Entity<AccessRequest>(e =>
        {
            e.ToTable("AccessRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.HandledBy).HasMaxLength(256);
            e.HasIndex(x => x.RequestedUtc);
            e.HasIndex(x => x.Email);
        });
    }
}
