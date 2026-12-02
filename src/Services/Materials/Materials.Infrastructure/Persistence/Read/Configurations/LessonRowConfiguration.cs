using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class LessonRowConfiguration : IEntityTypeConfiguration<LessonRow>
{
    public void Configure(EntityTypeBuilder<LessonRow> builder)
    {
        builder.ToTable("lesso_lesson", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("lesso_id");
        builder.Property(x => x.CourseModuleId).HasColumnName("cumod_id");
        builder.Property(x => x.Order).HasColumnName("lesso_order");
        builder.Property(x => x.ContentId).HasColumnName("contx_id");

        builder.HasOne(x => x.CourseModule).WithMany(x => x.Lessons).HasForeignKey(x => x.CourseModuleId);
        builder.HasOne(x => x.Content).WithMany().HasForeignKey(x => x.ContentId);
    }
}
