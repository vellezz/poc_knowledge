using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Languages;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ContentVersionConfiguration : IEntityTypeConfiguration<ContentVersion>
{
    public const string PublishedIndex = "UQ_covex_contx_id_covex_language_covex_state_published";

    public const string VersionNoIndex = "UQ_covex_contx_id_covex_language_covex_version_no";

    public void Configure(EntityTypeBuilder<ContentVersion> builder)
    {
        builder.ToTable("covex_content_version", "materials", t =>
        {
            t.HasCheckConstraint("CK_covex_covex_state", "[covex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
        });

        builder.HasKey(x => x.Id).HasName("PK_covex_content_version");

        builder.Property(x => x.Id).HasColumnName("covex_id").HasConversion(IdConversions.ContentVersionId).ValueGeneratedNever();
        builder.Property(x => x.ContentId).HasColumnName("contx_id").HasConversion(IdConversions.ContentId);
        builder.Property(x => x.Language).HasColumnName("covex_language").HasMaxLength(10);
        builder.Property(x => x.VersionNo).HasColumnName("covex_version_no").HasConversion(IdConversions.VersionNo);
        builder.Property(x => x.State).HasColumnName("covex_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.Title).HasColumnName("covex_title").HasMaxLength(300);
        builder.Property(x => x.Summary).HasColumnName("covex_summary");
        builder.Property(x => x.DurationSec).HasColumnName("covex_duration_sec");
        builder.Property(x => x.Level).HasColumnName("covex_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName("covex_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName("covex_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName("covex_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName("covex_review_due_at");
        builder.Property(x => x.IsMajorChange).HasColumnName("covex_is_major_change").HasDefaultValue(false, "DF_covex_covex_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName("covex_id_source").HasConversion(IdConversions.ContentVersionId);
        builder.ComplexProperty(x => x.Completion, completion =>
        {
            completion.Property(c => c.Percent).HasColumnName("covex_completion_percent");
            completion.Property(c => c.MinSec).HasColumnName("covex_completion_min_sec");
        });
        builder.ComplexProperty(x => x.Body, body =>
        {
            body.Property(b => b.Markdown).HasColumnName("covex_body_markdown");
            body.Property(b => b.Json).HasColumnName("covex_body_json");
            body.Property(b => b.Text).HasColumnName("covex_body_text");
            body.Property(b => b.FormatVersion).HasColumnName("covex_body_format_version");
            body.Property(b => b.SchemaVersion).HasColumnName("covex_body_schema_version");
        });
        builder.Property(x => x.MinAppVersion).HasColumnName("covex_min_app_version").HasMaxLength(20);
        builder.Property(x => x.AllowOffline).HasColumnName("covex_allow_offline").HasDefaultValue(false, "DF_covex_covex_allow_offline");
        builder.Property(x => x.OfflineSizeBytes).HasColumnName("covex_offline_size_bytes");
        builder.Property(x => x.RowVersion).HasColumnName("covex_row_version").IsRowVersion();

        builder.HasMany(x => x.Experiences).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvexp_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Tags).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvtag_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.People).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvper_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Sources).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvsrc_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.FollowUps).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvfol_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.References).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvref_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Media).WithOne().HasForeignKey(ContentVersionChildren.VersionId).HasConstraintName("FK_cvmed_covex_id").OnDelete(DeleteBehavior.Cascade);

        // Odwołania do innych agregatów: tylko klucz obcy schematu, bez nawigacji.
        builder.HasOne<Content>().WithMany().HasForeignKey(x => x.ContentId).HasConstraintName("FK_covex_contx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ContentVersion>().WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName("FK_covex_covex_id_source").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ContentId).HasDatabaseName("IX_covex_contx_id");
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName("IX_covex_covex_id_source");
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_covex_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_covex_covex_language");
        builder.HasIndex(x => new { x.ContentId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName(VersionNoIndex);

        // Ostateczny arbiter wyścigu publikacji: najwyżej jedna opublikowana wersja w linii języka. Stan jest w kluczu indeksu
        // (nie tylko w filtrze), żeby zapis, który zdejmuje poprzednią wersję i publikuje nową, wykonał zmiany w tej kolejności:
        // unikalność jest sprawdzana po każdej instrukcji.
        builder.HasIndex(x => new { x.ContentId, x.Language, x.State }).IsUnique().HasDatabaseName(PublishedIndex).HasFilter("[covex_state] = 'published'");

        builder.Ignore(x => x.DomainEvents);
    }
}
