using Materials.Activity.Domain.Progress;
using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.Configurations;

public sealed class UserContentStateConfiguration : IEntityTypeConfiguration<UserContentState>
{
    public void Configure(EntityTypeBuilder<UserContentState> builder)
    {
        builder.ToTable("ucsta_user_content_state", "activity", t =>
        {
            t.HasCheckConstraint("CK_ucsta_ucsta_status", "[ucsta_status] IN ('started', 'completed')");
            t.HasCheckConstraint("CK_ucsta_ucsta_progress_percent", "[ucsta_progress_percent] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_ucsta_ucsta_max_position", "[ucsta_max_position] >= 0");
            t.HasCheckConstraint("CK_ucsta_ucsta_time_spent_sec", "[ucsta_time_spent_sec] >= 0");
        });

        builder.HasKey(x => x.Id).HasName("PK_ucsta_user_content_state");

        builder.Property(x => x.Id).HasColumnName("ucsta_id");
        builder.Property(x => x.UserId).HasColumnName("ucsta_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("ucsta_content_id");
        builder.Property(x => x.LastVersionId).HasColumnName("ucsta_last_version_id");
        builder.Property(x => x.ProgressPercent).HasColumnName("ucsta_progress_percent");
        builder.Property(x => x.MaxPosition).HasColumnName("ucsta_max_position");
        builder.Property(x => x.TimeSpentSec).HasColumnName("ucsta_time_spent_sec");
        builder.Property(x => x.Status).HasColumnName("ucsta_status").HasMaxLength(16)
            .HasConversion(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<UserContentStatus>(v, true));
        builder.Property(x => x.FirstOpenedAt).HasColumnName("ucsta_first_opened_at");
        builder.Property(x => x.LastActivityAt).HasColumnName("ucsta_last_activity_at");
        builder.Property(x => x.CompletedAt).HasColumnName("ucsta_completed_at");
        builder.Property(x => x.ClientUpdatedAt).HasColumnName("ucsta_client_updated_at");

        builder.HasIndex(x => new { x.UserId, x.ContentId }).IsUnique().HasDatabaseName("UQ_ucsta_ucsta_user_id_ucsta_content_id");
    }
}
