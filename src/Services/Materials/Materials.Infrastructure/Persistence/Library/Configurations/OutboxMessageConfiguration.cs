using Materials.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Library.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("aoutb_outbox_message", "activity");

        builder.HasKey(x => x.Id).HasName("PK_aoutb_outbox_message");

        builder.Property(x => x.Id).HasColumnName("aoutb_id");
        builder.Property(x => x.Type).HasColumnName("aoutb_type").HasMaxLength(200);
        builder.Property(x => x.Payload).HasColumnName("aoutb_payload");
        builder.Property(x => x.CreatedAt).HasColumnName("aoutb_created_at");
        builder.Property(x => x.PublishedAt).HasColumnName("aoutb_published_at");
        builder.Property(x => x.HandledAt).HasColumnName("aoutb_handled_at");
        builder.Property(x => x.SentAt).HasColumnName("aoutb_sent_at");

        // Niedokończone wiersze (oba kanały) w kolejności zapisu: zaległości outboxa.
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_aoutb_aoutb_created_at").HasFilter("[aoutb_sent_at] IS NULL");
        // Dispatcher czyta zaległości każdego kanału osobno, w kolejności zapisu (klucz klastrowy Id rozstrzyga remisy).
        builder.HasIndex(x => x.CreatedAt, "IX_aoutb_aoutb_created_at_unpublished")
            .HasDatabaseName("IX_aoutb_aoutb_created_at_unpublished").HasFilter("[aoutb_published_at] IS NULL");
        builder.HasIndex(x => x.CreatedAt, "IX_aoutb_aoutb_created_at_unhandled")
            .HasDatabaseName("IX_aoutb_aoutb_created_at_unhandled").HasFilter("[aoutb_handled_at] IS NULL");
    }
}
