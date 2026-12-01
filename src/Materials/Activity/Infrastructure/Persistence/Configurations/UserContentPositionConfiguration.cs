using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.Configurations;

public sealed class UserContentPositionConfiguration : IEntityTypeConfiguration<UserContentPosition>
{
    public void Configure(EntityTypeBuilder<UserContentPosition> builder)
    {
        builder.ToTable("ucpos_user_content_position", "activity", t =>
        {
            t.HasCheckConstraint("CK_ucpos_ucpos_position", "[ucpos_position] >= 0");
        });

        builder.HasKey(x => x.Id).HasName("PK_ucpos_user_content_position");

        builder.Property(x => x.Id).HasColumnName("ucpos_id");
        builder.Property(x => x.UserId).HasColumnName("ucpos_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("ucpos_content_id");
        builder.Property(x => x.Language).HasColumnName("ucpos_language").HasMaxLength(10);
        builder.Property(x => x.Position).HasColumnName("ucpos_position");
        builder.Property(x => x.UpdatedAt).HasColumnName("ucpos_updated_at");

        builder.HasIndex(x => new { x.UserId, x.ContentId, x.Language }).IsUnique()
            .HasDatabaseName("UQ_ucpos_ucpos_user_id_ucpos_content_id_ucpos_language");
    }
}
