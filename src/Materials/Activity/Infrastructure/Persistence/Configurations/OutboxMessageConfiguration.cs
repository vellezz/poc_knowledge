using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.Configurations;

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
        builder.Property(x => x.SentAt).HasColumnName("aoutb_sent_at");

        // Dispatcher czyta niewysłane wiadomości w kolejności zapisu.
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_aoutb_aoutb_created_at").HasFilter("[aoutb_sent_at] IS NULL");
    }
}
