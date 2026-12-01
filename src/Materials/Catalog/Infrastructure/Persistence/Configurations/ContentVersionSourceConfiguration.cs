using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionSourceConfiguration : IEntityTypeConfiguration<Entities.ContentVersionSource>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionSource> builder)
    {
        builder.ToTable("cvsrc_content_version_source", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cvsrc_content_version_source");

        builder.Property(x => x.Id).HasColumnName("cvsrc_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Code).HasColumnName("cvsrc_code").HasMaxLength(64);
        builder.Property(x => x.Order).HasColumnName("cvsrc_order");
        builder.Property(x => x.Text).HasColumnName("cvsrc_text");
        builder.Property(x => x.Url).HasColumnName("cvsrc_url").HasMaxLength(2000);
        builder.Property(x => x.Doi).HasColumnName("cvsrc_doi").HasMaxLength(200);

        builder.HasOne(x => x.Version).WithMany(x => x.Sources).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvsrc_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.Code }).IsUnique().HasDatabaseName("UQ_cvsrc_covex_id_cvsrc_code");
    }
}
