using Materials.Infrastructure.Persistence.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class LearnerConfiguration : IEntityTypeConfiguration<Learner>
{
    public void Configure(EntityTypeBuilder<Learner> builder)
    {
        builder.ToTable("lrner_learner");

        builder.HasKey(x => x.Id).HasName("PK_lrner_learner");

        builder.Property(x => x.Id).HasColumnName("lrner_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("lrner_user_id").HasMaxLength(64);
        builder.Property(x => x.LastTouchedAt).HasColumnName("lrner_last_touched_at");
        builder.Property(x => x.TouchCount).HasColumnName("lrner_touch_count");
        builder.Property<byte[]>(ShadowProperties.RowVersion).HasColumnName("lrner_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UQ_lrner_lrner_user_id");

    }
}
