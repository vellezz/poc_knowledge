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
        builder.Property(x => x.DurationSec).HasColumnName($"{prefix}_duration_sec");
        builder.Property(x => x.Level).HasColumnName($"{prefix}_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName($"{prefix}_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName($"{prefix}_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName($"{prefix}_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName($"{prefix}_review_due_at");
        builder.Property(x => x.IsMajorChange).HasColumnName($"{prefix}_is_major_change").HasDefaultValue(false, $"DF_{prefix}_{prefix}_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName($"{prefix}_id_source");
        builder.Property(x => x.RowVersion).HasColumnName($"{prefix}_row_version").IsRowVersion().HasConversion<byte[]>();

        builder.HasOne<TVersion>().WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName($"FK_{prefix}_{prefix}_id_source").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName($"IX_{prefix}_{prefix}_id_source");
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName($"FK_{prefix}_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName($"IX_{prefix}_{prefix}_language");
    }
}
