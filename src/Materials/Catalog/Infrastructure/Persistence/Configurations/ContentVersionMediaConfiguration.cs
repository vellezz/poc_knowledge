using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionMediaConfiguration : IEntityTypeConfiguration<Entities.ContentVersionMedia>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionMedia> builder)
    {
        builder.ToTable("cvmed_content_version_media", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cvmed_content_version_media");

        builder.Property(x => x.Id).HasColumnName("cvmed_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.MediaId).HasColumnName("cvmed_media_id");

        builder.HasOne(x => x.Version).WithMany(x => x.Media).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvmed_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.MediaId }).IsUnique().HasDatabaseName("UQ_cvmed_covex_id_cvmed_media_id");
    }
}
