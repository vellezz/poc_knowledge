using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public const string SlugIndex = "UQ_courx_courx_slug";

    /// <summary>Właściwość cienia ze znacznikiem współbieżności wiersza kursu.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courx_course", "materials");

        builder.HasKey(x => x.Id).HasName("PK_courx_course");

        builder.Property(x => x.Id).HasColumnName("courx_id").HasConversion(IdConversions.CourseId).ValueGeneratedNever();
        builder.Property(x => x.Slug).HasColumnName("courx_slug").HasMaxLength(200).HasConversion(IdConversions.Slug);
        builder.Property(x => x.CreatedAt).HasColumnName("courx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("courx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("courx_is_deleted").HasDefaultValue(false, "DF_courx_courx_is_deleted");
        builder.Property(x => x.LastPublishedAt).HasColumnName("courx_last_published_at");
        // Wiersz kursu rozstrzyga wyścigi publikacji, zapisu szkicu i usunięcia (współbieżność optymistyczna).
        builder.Property<byte[]>(RowVersion).HasColumnName("courx_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName(SlugIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
