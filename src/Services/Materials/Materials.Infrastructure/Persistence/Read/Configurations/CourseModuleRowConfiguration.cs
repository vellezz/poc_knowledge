using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class CourseModuleRowConfiguration : IEntityTypeConfiguration<CourseModuleRow>
{
    public void Configure(EntityTypeBuilder<CourseModuleRow> builder)
    {
        builder.ToTable("cumod_course_module", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cumod_id");
        builder.Property(x => x.CourseVersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.Order).HasColumnName("cumod_order");
        builder.Property(x => x.Title).HasColumnName("cumod_title").HasMaxLength(300);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Modules).HasForeignKey(x => x.CourseVersionId);
    }
}
