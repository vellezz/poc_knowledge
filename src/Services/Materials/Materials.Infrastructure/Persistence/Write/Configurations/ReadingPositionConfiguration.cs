using Materials.Domain.Languages;
using Materials.Domain.Library.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ReadingPositionConfiguration : IEntityTypeConfiguration<ReadingPosition>
{
    public void Configure(EntityTypeBuilder<ReadingPosition> builder)
    {
        builder.ToTable("ucpos_user_content_position", "materials", t =>
        {
            t.HasCheckConstraint("CK_ucpos_ucpos_position", "[ucpos_position] >= 0");
        });

        builder.Property<Guid>(ContentProgressConfiguration.PositionId).HasColumnName("ucpos_id");
        builder.HasKey(ContentProgressConfiguration.PositionId).HasName("PK_ucpos_user_content_position");

        builder.Property<ContentProgressId>(ContentProgressConfiguration.ProgressId).HasColumnName("ucsta_id")
            .HasConversion(IdConversions.ContentProgressId);
        builder.Property(x => x.UserId).HasColumnName("ucpos_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ContentId).HasColumnName("ucpos_content_id");
        builder.Property(x => x.Language).HasColumnName("ucpos_language").HasMaxLength(10);
        builder.Property(x => x.Position).HasColumnName("ucpos_position");
        builder.Property(x => x.UpdatedAt).HasColumnName("ucpos_updated_at");
        builder.Property<byte[]>(ContentProgressConfiguration.RowVersion).HasColumnName("ucpos_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(ContentProgressConfiguration.ProgressId).HasDatabaseName("IX_ucpos_ucsta_id");
        builder.HasIndex(x => new { x.UserId, x.ContentId, x.Language }).IsUnique()
            .HasDatabaseName("UQ_ucpos_ucpos_user_id_ucpos_content_id_ucpos_language");
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_ucpos_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_ucpos_ucpos_language");
    }
}
