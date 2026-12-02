using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class UserContentStateRowConfiguration : IEntityTypeConfiguration<UserContentStateRow>
{
    public void Configure(EntityTypeBuilder<UserContentStateRow> builder)
    {
        builder.ToTable("ucsta_user_content_state", "materials");
        builder.HasKey(x => x.Id);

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
    }
}
