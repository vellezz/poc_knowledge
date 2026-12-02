using Materials.Domain.Codes;
using Materials.Domain.Experiences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ExperienceConfiguration : IEntityTypeConfiguration<Experience>
{
    public const string KeyIndex = "UQ_exper_exper_code";

    public void Configure(EntityTypeBuilder<Experience> builder)
    {
        builder.ToTable("exper_experience", "materials");

        builder.HasKey(x => x.Id).HasName("PK_exper_experience");

        builder.Property(x => x.Id).HasColumnName("exper_id").HasConversion(IdConversions.ExperienceId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("exper_code").HasMaxLength(64);
        builder.Property(x => x.Name).HasColumnName("exper_name").HasMaxLength(200);

        // An alternate key, not just a unique index: dictionary foreign keys point at the code.
        builder.HasAlternateKey(x => x.Code).HasName(KeyIndex);

        builder.Ignore(x => x.DomainEvents);

        builder.HasData(
            new { Id = ExperienceId.From(Guid.Parse("00000000-0000-7000-8000-0000000000e1")), Code = ExperienceCode.FromTrusted("mental"), Name = "Mental" },
            new { Id = ExperienceId.From(Guid.Parse("00000000-0000-7000-8000-0000000000e2")), Code = ExperienceCode.FromTrusted("fizjo"), Name = "Fizjo" });
    }
}
