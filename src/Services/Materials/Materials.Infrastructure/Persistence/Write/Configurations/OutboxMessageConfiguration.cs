using Materials.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

/// <summary>
/// Jedna tabela outboxa dla zdarzeń całego serwisu (wcześniej po jednej na kontekst). Nazwy tabeli i kolumn zostają z modelu
/// sprzed scalenia kontekstów; własny outbox zastąpi outbox MassTransit.
/// </summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("coutb_outbox_message", "materials");

        builder.HasKey(x => x.Id).HasName("PK_coutb_outbox_message");

        builder.Property(x => x.Id).HasColumnName("coutb_id");
        builder.Property(x => x.Type).HasColumnName("coutb_type").HasMaxLength(200);
        builder.Property(x => x.Payload).HasColumnName("coutb_payload");
        builder.Property(x => x.CreatedAt).HasColumnName("coutb_created_at");
        builder.Property(x => x.PublishedAt).HasColumnName("coutb_published_at");
        builder.Property(x => x.HandledAt).HasColumnName("coutb_handled_at");
        builder.Property(x => x.SentAt).HasColumnName("coutb_sent_at");

        // Niedokończone wiersze (oba kanały) w kolejności zapisu: zaległości outboxa.
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_coutb_coutb_created_at").HasFilter("[coutb_sent_at] IS NULL");
        // Dispatcher czyta zaległości każdego kanału osobno, w kolejności zapisu (klucz klastrowy Id rozstrzyga remisy).
        builder.HasIndex(x => x.CreatedAt, "IX_coutb_coutb_created_at_unpublished")
            .HasDatabaseName("IX_coutb_coutb_created_at_unpublished").HasFilter("[coutb_published_at] IS NULL");
        builder.HasIndex(x => x.CreatedAt, "IX_coutb_coutb_created_at_unhandled")
            .HasDatabaseName("IX_coutb_coutb_created_at_unhandled").HasFilter("[coutb_handled_at] IS NULL");
    }
}
