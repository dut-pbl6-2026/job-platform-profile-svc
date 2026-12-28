using Microsoft.EntityFrameworkCore;
using Profile.Core.Entities;

namespace Profile.Infrastructure.Data;

/// <summary>
/// EF Core DbContext cho Profile Service — DB job_platform_profile (SEC-08, SRS DB-01-01).
/// Cấu hình Fluent API: Unique index UserId, check constraint proficiency, cascade delete cho sub-entities.
/// </summary>
public class ProfileDbContext : DbContext
{
    public ProfileDbContext(DbContextOptions<ProfileDbContext> options) : base(options) { }

    public DbSet<UserProfile> Profiles => Set<UserProfile>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<WorkExperience> WorkExperiences => Set<WorkExperience>();
    public DbSet<Education> Educations => Set<Education>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Award> Awards => Set<Award>();
    public DbSet<VolunteerExperience> VolunteerExperiences => Set<VolunteerExperience>();
    public DbSet<Publication> Publications => Set<Publication>();
    public DbSet<ProfileLink> ProfileLinks => Set<ProfileLink>();
    public DbSet<CustomSection> CustomSections => Set<CustomSection>();
    public DbSet<CustomSectionEntry> CustomSectionEntries => Set<CustomSectionEntry>();
    public DbSet<CvDocument> CvDocuments => Set<CvDocument>();
    public DbSet<CvSupplementItem> CvSupplements => Set<CvSupplementItem>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // ── UserProfile ──────────────────────────────────────────────────────────
        b.Entity<UserProfile>(e =>
        {
            e.ToTable("profiles");
            e.HasKey(x => x.Id);

            // 1:1 logic với Auth Service — UserId phải unique
            e.HasIndex(x => x.UserId).IsUnique();
            e.Property(x => x.UserId).IsRequired();

            e.Property(x => x.FullName).HasMaxLength(128).IsRequired();
            e.Property(x => x.Headline).HasMaxLength(256);
            e.Property(x => x.Summary).HasMaxLength(2000);
            e.Property(x => x.AvatarUrl).HasMaxLength(512);
            e.Property(x => x.AvatarBytes).HasColumnType("bytea");
            e.Property(x => x.AvatarContentType).HasMaxLength(64);

            // SEC-08: PII fields stored as ciphertext — no length limit for Base64(Nonce+Tag+Cipher)
            e.Property(x => x.PhoneEncrypted).HasColumnName("phone");
            e.Property(x => x.AddressEncrypted).HasColumnName("address");
            e.Property(x => x.DateOfBirthEncrypted).HasColumnName("date_of_birth");

            // Cascade delete sub-entities when profile is deleted
            e.HasMany(x => x.Skills)
                .WithOne(x => x.Profile)
                .HasForeignKey(x => x.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(x => x.Experiences)
                .WithOne(x => x.Profile)
                .HasForeignKey(x => x.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(x => x.Educations)
                .WithOne(x => x.Profile)
                .HasForeignKey(x => x.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Skill ────────────────────────────────────────────────────────────────
        b.Entity<Skill>(e =>
        {
            e.ToTable("skills");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Proficiency).HasColumnName("proficiency").IsRequired();
            e.Property(x => x.YearsOfExperience).HasColumnName("years_of_experience").IsRequired();

            // DB-level check constraints (domain already validates, defense in depth).
            // NOTE: SQL references snake_case columns — keep HasColumnName in sync.
            e.ToTable(t => t.HasCheckConstraint("CK_skills_proficiency", "proficiency >= 1 AND proficiency <= 5"));
            e.ToTable(t => t.HasCheckConstraint("CK_skills_years", "years_of_experience >= 0"));

            e.HasIndex(x => x.ProfileId);
        });

        // ── WorkExperience ───────────────────────────────────────────────────────
        b.Entity<WorkExperience>(e =>
        {
            e.ToTable("work_experiences");
            e.HasKey(x => x.Id);
            e.Property(x => x.Company).HasMaxLength(256).IsRequired();
            e.Property(x => x.Title).HasMaxLength(128).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.IsCurrent).HasDefaultValue(false);
            e.HasIndex(x => x.ProfileId);
        });

        // ── Education ────────────────────────────────────────────────────────────
        b.Entity<Education>(e =>
        {
            e.ToTable("educations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Institution).HasMaxLength(256).IsRequired();
            e.Property(x => x.Degree).HasMaxLength(128);
            e.Property(x => x.Field).HasMaxLength(128);
            e.Property(x => x.Grade).HasMaxLength(32);
            e.Property(x => x.Description).HasMaxLength(Education.MaxDescriptionLength);
            e.HasIndex(x => x.ProfileId);
        });

        // ── Extended profile sections ────────────────────────────────────────────
        ConfigureSection<Project>(b, "projects");
        b.Entity<Project>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Project.MaxNameLength).IsRequired();
            e.Property(x => x.Role).HasMaxLength(Project.MaxRoleLength);
            e.Property(x => x.Description).HasMaxLength(Project.MaxDescriptionLength);
            e.Property(x => x.Url).HasMaxLength(Project.MaxUrlLength);
        });

        ConfigureSection<Certification>(b, "certifications");
        b.Entity<Certification>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Certification.MaxNameLength).IsRequired();
            e.Property(x => x.Issuer).HasMaxLength(Certification.MaxIssuerLength);
            e.Property(x => x.CredentialId).HasMaxLength(Certification.MaxCredentialIdLength);
            e.Property(x => x.CredentialUrl).HasMaxLength(Certification.MaxUrlLength);
        });

        ConfigureSection<Language>(b, "languages");
        b.Entity<Language>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Language.MaxNameLength).IsRequired();
            e.Property(x => x.Level).HasMaxLength(Language.MaxLevelLength).IsRequired();
        });

        ConfigureSection<Award>(b, "awards");
        b.Entity<Award>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(Award.MaxTitleLength).IsRequired();
            e.Property(x => x.Issuer).HasMaxLength(Award.MaxIssuerLength);
            e.Property(x => x.Description).HasMaxLength(Award.MaxDescriptionLength);
        });

        ConfigureSection<VolunteerExperience>(b, "volunteer_experiences");
        b.Entity<VolunteerExperience>(e =>
        {
            e.Property(x => x.Organization).HasMaxLength(VolunteerExperience.MaxOrganizationLength).IsRequired();
            e.Property(x => x.Role).HasMaxLength(VolunteerExperience.MaxRoleLength);
            e.Property(x => x.Description).HasMaxLength(VolunteerExperience.MaxDescriptionLength);
        });

        ConfigureSection<Publication>(b, "publications");
        b.Entity<Publication>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(Publication.MaxTitleLength).IsRequired();
            e.Property(x => x.Venue).HasMaxLength(Publication.MaxVenueLength);
            e.Property(x => x.Url).HasMaxLength(Publication.MaxUrlLength);
            e.Property(x => x.Doi).HasMaxLength(Publication.MaxDoiLength);
            e.Property(x => x.Description).HasMaxLength(Publication.MaxDescriptionLength);
        });

        ConfigureSection<ProfileLink>(b, "profile_links");
        b.Entity<ProfileLink>(e =>
        {
            e.Property(x => x.Label).HasMaxLength(ProfileLink.MaxLabelLength).IsRequired();
            e.Property(x => x.Url).HasMaxLength(ProfileLink.MaxUrlLength).IsRequired();
        });

        ConfigureSection<CustomSection>(b, "custom_sections");
        b.Entity<CustomSection>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(CustomSection.MaxTitleLength).IsRequired();
            e.HasMany(x => x.Entries)
                .WithOne(x => x.CustomSection)
                .HasForeignKey(x => x.CustomSectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CustomSectionEntry>(e =>
        {
            e.ToTable("custom_section_entries");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CustomSectionId);
            e.Property(x => x.Title).HasMaxLength(CustomSectionEntry.MaxTitleLength).IsRequired();
            e.Property(x => x.Subtitle).HasMaxLength(CustomSectionEntry.MaxSubtitleLength);
            e.Property(x => x.Description).HasMaxLength(CustomSectionEntry.MaxDescriptionLength);
        });

        // ── CV builder ───────────────────────────────────────────────────────────
        b.Entity<CvDocument>(e =>
        {
            e.ToTable("cv_documents");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ProfileId).IsUnique();
            e.HasOne(x => x.Profile).WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.TemplateCode).HasMaxLength(50).IsRequired();
            e.Property(x => x.StyleJson).HasMaxLength(CvDocument.MaxStyleJsonLength).IsRequired();
            e.Property(x => x.SectionOrderJson).HasMaxLength(CvDocument.MaxSectionOrderJsonLength).IsRequired();
            e.Property(x => x.Locale).HasMaxLength(5).IsRequired();
            e.Property(x => x.Version).IsConcurrencyToken();
        });

        b.Entity<CvSupplementItem>(e =>
        {
            e.ToTable("cv_supplements");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ProfileId);
            e.HasOne(x => x.Profile).WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.SectionType).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(CvSupplementItem.MaxTitleLength).IsRequired();
            e.Property(x => x.Subtitle).HasMaxLength(CvSupplementItem.MaxSubtitleLength);
            e.Property(x => x.Description).HasMaxLength(CvSupplementItem.MaxDescriptionLength);
            e.Property(x => x.Url).HasMaxLength(CvSupplementItem.MaxUrlLength);
            e.Property(x => x.PayloadJson).HasMaxLength(CvSupplementItem.MaxPayloadJsonLength).IsRequired();
            // Of two concurrent promotions only the first may create the profile entry.
            e.Property(x => x.IsPromoted).IsConcurrencyToken();
        });
    }

    private static void ConfigureSection<T>(ModelBuilder b, string table) where T : ProfileSectionEntity
    {
        b.Entity<T>(e =>
        {
            e.ToTable(table);
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ProfileId);
            e.HasOne(x => x.Profile).WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
