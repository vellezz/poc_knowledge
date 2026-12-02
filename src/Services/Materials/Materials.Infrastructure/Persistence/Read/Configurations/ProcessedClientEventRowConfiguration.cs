using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ProcessedClientEventRowConfiguration : IEntityTypeConfiguration<ProcessedClientEventRow>
{
    public void Configure(EntityTypeBuilder<ProcessedClientEventRow> builder)
    {
        builder.ToTable("pcevt_processed_client_event", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("pcevt_id");
        builder.Property(x => x.UserId).HasColumnName("pcevt_user_id").HasMaxLength(64);
        builder.Property(x => x.ClientEventId).HasColumnName("pcevt_client_event_id");
        builder.Property(x => x.ReceivedAt).HasColumnName("pcevt_received_at");
    }
}
