using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class CourseWriteConfiguration : IEntityTypeConfiguration<Course>
{
    public const string SlugIndex = "UQ_courx_courx_slug";

    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courx_course", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_courx_course");

        builder.Property(x => x.Id).HasColumnName("courx_id").HasConversion(IdConversions.CourseId).ValueGeneratedNever();
        builder.Property(x => x.Slug).HasColumnName("courx_slug").HasMaxLength(200).HasConversion(IdConversions.Slug);
        builder.Property(x => x.CreatedAt).HasColumnName("courx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("courx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("courx_is_deleted").HasDefaultValue(false, "DF_courx_courx_is_deleted");

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName(SlugIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
