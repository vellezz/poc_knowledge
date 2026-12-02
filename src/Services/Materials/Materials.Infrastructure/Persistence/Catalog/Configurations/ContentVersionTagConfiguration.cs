using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class ContentVersionTagConfiguration : IEntityTypeConfiguration<Entities.ContentVersionTag>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionTag> builder)
    {
        builder.ToTable("cvtag_content_version_tag", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cvtag_content_version_tag");

        builder.Property(x => x.Id).HasColumnName("cvtag_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.TagCode).HasColumnName("cvtag_tag_code").HasMaxLength(64);

        builder.HasOne(x => x.Version).WithMany(x => x.Tags).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvtag_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.TagCode }).IsUnique().HasDatabaseName("UQ_cvtag_covex_id_cvtag_tag_code");
    }
}
