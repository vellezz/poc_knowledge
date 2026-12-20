using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courx_course");

        builder.HasKey(x => x.Id).HasName("PK_courx_course");

        builder.Property(x => x.Id).HasColumnName("courx_id").ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).HasColumnName("courx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("courx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("courx_is_deleted").HasDefaultValue(false, "DF_courx_courx_is_deleted");
        builder.Property(x => x.LastPublishedAt).HasColumnName("courx_last_published_at");
        builder.Property<byte[]>(ShadowProperties.RowVersion).HasColumnName("courx_row_version").IsRowVersion().IsRequired();

        builder.HasQueryFilter(x => !x.IsDeleted);
        builder.HasIndex(x => new { x.UpdatedAt, x.Id }).HasDatabaseName("IX_courx_courx_updated_at_courx_id").HasFilter("[courx_is_deleted] = 0");
    }
}
