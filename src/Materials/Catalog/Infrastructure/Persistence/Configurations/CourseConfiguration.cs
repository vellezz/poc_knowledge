using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Entities.Course>
{
    public void Configure(EntityTypeBuilder<Entities.Course> builder)
    {
        builder.ToTable("courx_course", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_courx_course");

        builder.Property(x => x.Id).HasColumnName("courx_id");
        builder.Property(x => x.Slug).HasColumnName("courx_slug").HasMaxLength(200);
        builder.Property(x => x.CreatedAt).HasColumnName("courx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("courx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("courx_is_deleted").HasDefaultValue(false, "DF_courx_courx_is_deleted");

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("UQ_courx_courx_slug");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
