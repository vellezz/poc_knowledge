using Materials.Domain.Codes;
using Materials.Domain.Languages;
using Materials.Domain.Terms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

/// <summary>Pojęcia bez filtra miękkiego usunięcia: repozytorium mówi wprost, czy widzi usunięte.</summary>
internal sealed class TermConfiguration : IEntityTypeConfiguration<Term>
{
    public const string KeyIndex = "UQ_termx_termx_code_termx_language";

    public void Configure(EntityTypeBuilder<Term> builder)
    {
        builder.ToTable("termx_term", "materials");

        builder.HasKey(x => x.Id).HasName("PK_termx_term");

        builder.Property(x => x.Id).HasColumnName("termx_id").HasConversion(IdConversions.TermId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("termx_code").HasMaxLength(64).HasConversion(IdConversions.DictionaryCode);
        builder.Property(x => x.Name).HasColumnName("termx_name").HasMaxLength(300);
        builder.Property(x => x.Definition).HasColumnName("termx_definition");
        builder.Property(x => x.Language).HasColumnName("termx_language").HasMaxLength(10);
        builder.Property(x => x.UpdatedAt).HasColumnName("termx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("termx_is_deleted").HasDefaultValue(false, "DF_termx_termx_is_deleted");

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName(KeyIndex);
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_termx_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_termx_termx_language");

        builder.Ignore(x => x.DomainEvents);
    }
}
