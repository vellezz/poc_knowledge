using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal static class EditorialVersionColumns
{
    // What every kind of version stores the same way; the prefix is the column prefix of its table (covex, cuvex).
    public static void Map<TVersion, TId>(EntityTypeBuilder<TVersion> builder, string prefix)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
    {
        builder.ToTable(t => t.HasCheckConstraint($"CK_{prefix}_{prefix}_state", EnumCheck.In<VersionState>($"{prefix}_state")));

        builder.Property(x => x.Id).HasColumnName($"{prefix}_id").ValueGeneratedNever();
        builder.Property(x => x.Language).HasColumnName($"{prefix}_language").HasMaxLength(10);
        builder.Property(x => x.VersionNo).HasColumnName($"{prefix}_version_no");
        builder.Property(x => x.State).HasColumnName($"{prefix}_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.Title).HasColumnName($"{prefix}_title").HasMaxLength(300);
        builder.Property(x => x.Summary).HasColumnName($"{prefix}_summary");
        builder.ComplexProperty(x => x.Body, body =>
        {
            body.Property(b => b.Markdown).HasColumnName($"{prefix}_body_markdown");
            body.Property(b => b.FormatVersion).HasColumnName($"{prefix}_body_format_version");
        });
        builder.Property(x => x.DurationSec).HasColumnName($"{prefix}_duration_sec");
        builder.Property(x => x.Level).HasColumnName($"{prefix}_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName($"{prefix}_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName($"{prefix}_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName($"{prefix}_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName($"{prefix}_review_due_at");
        builder.Property(x => x.PublishAt).HasColumnName($"{prefix}_publish_at");
        builder.Property(x => x.PublishBy).HasColumnName($"{prefix}_publish_by").HasMaxLength(64);
        builder.Property(x => x.SourceVersionId).HasColumnName($"{prefix}_id_source");
        builder.Property(x => x.RowVersion).HasColumnName($"{prefix}_row_version").IsRowVersion().HasConversion<byte[]>();

        builder.HasOne<TVersion>().WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName($"FK_{prefix}_{prefix}_id_source").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName($"IX_{prefix}_{prefix}_id_source");
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName($"FK_{prefix}_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName($"IX_{prefix}_{prefix}_language");
        // The readers' synchronisation walks the versions in the order of their changes.
        builder.HasIndex(x => x.RowVersion).HasDatabaseName($"IX_{prefix}_{prefix}_row_version");
        // What is past its review day is looked for among the published versions only.
        builder.HasIndex(x => x.ReviewDueAt).HasDatabaseName($"IX_{prefix}_{prefix}_review_due_at")
            .HasFilter($"[{prefix}_state] = 'published' AND [{prefix}_review_due_at] IS NOT NULL");
        // The worker asks every minute which planned publications are due; few versions ever have a plan.
        builder.HasIndex(x => x.PublishAt).HasDatabaseName($"IX_{prefix}_{prefix}_publish_at").HasFilter($"[{prefix}_publish_at] IS NOT NULL");
    }

    // The log is part of the version: a transition appends its entry and both are saved together.
    public static void MapWorkflowLog<TVersion, TId>(EntityTypeBuilder<TVersion> builder, string table, string prefix, string versionIdColumn)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
    {
        builder.OwnsMany(x => x.WorkflowLog, log =>
        {
            log.ToTable(table, t =>
            {
                t.HasCheckConstraint($"CK_{prefix}_{prefix}_from_state", EnumCheck.In<VersionState>($"{prefix}_from_state"));
                t.HasCheckConstraint($"CK_{prefix}_{prefix}_to_state", EnumCheck.In<VersionState>($"{prefix}_to_state"));
            });
            log.Property<Guid>(VersionChildren.Id).HasColumnName($"{prefix}_id");
            log.HasKey(VersionChildren.Id).HasName($"PK_{table}");
            log.Property<TId>(VersionChildren.VersionId).HasColumnName(versionIdColumn);
            log.WithOwner().HasForeignKey(VersionChildren.VersionId).HasConstraintName($"FK_{prefix}_{versionIdColumn}");
            log.HasIndex(VersionChildren.VersionId).HasDatabaseName($"IX_{prefix}_{versionIdColumn}");

            log.Property(x => x.FromState).HasColumnName($"{prefix}_from_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
            log.Property(x => x.ToState).HasColumnName($"{prefix}_to_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
            log.Property(x => x.UserId).HasColumnName($"{prefix}_user_id").HasMaxLength(64);
            log.Property(x => x.At).HasColumnName($"{prefix}_at");
            log.Property(x => x.Comment).HasColumnName($"{prefix}_comment");
        });
    }
}
