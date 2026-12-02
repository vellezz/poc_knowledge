using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Languages;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class CourseVersionConfiguration : IEntityTypeConfiguration<CourseVersion>
{
    public const string PublishedIndex = "UQ_cuvex_courx_id_cuvex_language_published";

    public const string VersionNoIndex = "UQ_cuvex_courx_id_cuvex_language_cuvex_version_no";

    public void Configure(EntityTypeBuilder<CourseVersion> builder)
    {
        builder.ToTable("cuvex_course_version", "materials", t =>
        {
            t.HasCheckConstraint("CK_cuvex_cuvex_state", "[cuvex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
        });

        builder.HasKey(x => x.Id).HasName("PK_cuvex_course_version");

        builder.Property(x => x.Id).HasColumnName("cuvex_id").HasConversion(IdConversions.CourseVersionId).ValueGeneratedNever();
        builder.Property(x => x.CourseId).HasColumnName("courx_id").HasConversion(IdConversions.CourseId);
        builder.Property(x => x.Language).HasColumnName("cuvex_language").HasMaxLength(10);
        builder.Property(x => x.VersionNo).HasColumnName("cuvex_version_no").HasConversion(IdConversions.VersionNo);
        builder.Property(x => x.State).HasColumnName("cuvex_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.Title).HasColumnName("cuvex_title").HasMaxLength(300);
        builder.Property(x => x.Summary).HasColumnName("cuvex_summary");
        builder.Property(x => x.DurationSec).HasColumnName("cuvex_duration_sec");
        builder.Property(x => x.Level).HasColumnName("cuvex_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName("cuvex_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName("cuvex_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName("cuvex_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName("cuvex_review_due_at");
        builder.Property(x => x.IsMajorChange).HasColumnName("cuvex_is_major_change").HasDefaultValue(false, "DF_cuvex_cuvex_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName("cuvex_id_source").HasConversion(IdConversions.CourseVersionId);
        builder.Property(x => x.RowVersion).HasColumnName("cuvex_row_version").IsRowVersion();

        builder.HasMany(x => x.Experiences).WithOne().HasForeignKey(CourseVersionChildren.VersionId).HasConstraintName("FK_cuexp_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Tags).WithOne().HasForeignKey(CourseVersionChildren.VersionId).HasConstraintName("FK_cutag_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Modules).WithOne().HasForeignKey(CourseVersionChildren.VersionId).HasConstraintName("FK_cumod_cuvex_id").OnDelete(DeleteBehavior.Cascade);

        // Odwołania do innych agregatów: tylko klucz obcy schematu, bez nawigacji.
        builder.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).HasConstraintName("FK_cuvex_courx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CourseVersion>().WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName("FK_cuvex_cuvex_id_source").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CourseId).HasDatabaseName("IX_cuvex_courx_id");
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName("IX_cuvex_cuvex_id_source");
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_cuvex_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_cuvex_cuvex_language");
        builder.HasIndex(x => new { x.CourseId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName(VersionNoIndex);

        // Ostateczny arbiter wyścigu publikacji: najwyżej jedna opublikowana wersja w linii języka.
        builder.HasIndex(x => new { x.CourseId, x.Language }).IsUnique().HasDatabaseName(PublishedIndex).HasFilter("[cuvex_state] = 'published'");

        builder.Ignore(x => x.DomainEvents);
    }
}
