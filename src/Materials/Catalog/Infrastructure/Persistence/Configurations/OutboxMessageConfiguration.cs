using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("coutb_outbox_message", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_coutb_outbox_message");

        builder.Property(x => x.Id).HasColumnName("coutb_id");
        builder.Property(x => x.Type).HasColumnName("coutb_type").HasMaxLength(200);
        builder.Property(x => x.Payload).HasColumnName("coutb_payload");
        builder.Property(x => x.CreatedAt).HasColumnName("coutb_created_at");
        builder.Property(x => x.SentAt).HasColumnName("coutb_sent_at");

        // Dispatcher czyta niewysłane wiadomości w kolejności zapisu.
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_coutb_coutb_created_at").HasFilter("[coutb_sent_at] IS NULL");
    }
}
