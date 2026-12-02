using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class CourseRowConfiguration : IEntityTypeConfiguration<CourseRow>
{
    public void Configure(EntityTypeBuilder<CourseRow> builder)
    {
        builder.ToTable("courx_course", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("courx_id");
        builder.Property(x => x.Slug).HasColumnName("courx_slug").HasMaxLength(200);
        builder.Property(x => x.CreatedAt).HasColumnName("courx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("courx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("courx_is_deleted");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
