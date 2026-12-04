using Materials.Domain.Library.Favorites;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> builder)
    {
        builder.ToTable("favor_favorite", t => t.HasCheckConstraint("CK_favor_favor_kind", EnumCheck.In<FavoriteKind>("favor_kind")));

        builder.HasKey(x => x.Id).HasName("PK_favor_favorite");

        builder.Property(x => x.Id).HasColumnName("favor_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("favor_user_id").HasMaxLength(64);
        builder.Property(x => x.Kind).HasColumnName("favor_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<FavoriteKind>>();
        builder.Property(x => x.SubjectId).HasColumnName("favor_subject_id");
        builder.Property(x => x.AddedAt).HasColumnName("favor_added_at");

        builder.HasIndex(x => new { x.UserId, x.Kind, x.SubjectId }).IsUnique().HasDatabaseName("UQ_favor_favor_user_id_favor_kind_favor_subject_id");

    }
}
