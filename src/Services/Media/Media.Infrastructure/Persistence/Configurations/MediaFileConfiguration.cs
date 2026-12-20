using Media.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Media.Infrastructure.Persistence.Configurations;

internal sealed class MediaFileConfiguration : IEntityTypeConfiguration<MediaFile>
{
    private const string FileId = "FileId";
    private const string TextId = "Id";
    private const string LabelId = "Id";

    public void Configure(EntityTypeBuilder<MediaFile> builder)
    {
        builder.ToTable("mfile_media_file", t => t.HasCheckConstraint("CK_mfile_mfile_kind", "mfile_kind IN ('image', 'audio', 'attachment', 'video')"));

        builder.HasKey(x => x.Id).HasName("PK_mfile_media_file");

        builder.Property(x => x.Id).HasColumnName("mfile_id").ValueGeneratedNever();
        builder.Property(x => x.Kind).HasColumnName("mfile_kind").HasMaxLength(16)
            .HasConversion(kind => kind.ToString().ToLowerInvariant(), text => Enum.Parse<MediaKind>(text, true));
        builder.Property(x => x.ContentType).HasColumnName("mfile_content_type").HasMaxLength(100)
            .HasConversion(type => type.Value, text => MediaContentType.FromStored(text));
        builder.Property(x => x.SizeBytes).HasColumnName("mfile_size_bytes");
        builder.Property(x => x.StorageKey).HasColumnName("mfile_storage_key").HasMaxLength(MediaKey.MaxLength);
        builder.Property(x => x.OriginalFileName).HasColumnName("mfile_original_file_name").HasMaxLength(MediaLimits.FileNameMaxLength);
        builder.Property(x => x.CreatedBy).HasColumnName("mfile_created_by").HasMaxLength(64);
        builder.Property(x => x.CreatedAt).HasColumnName("mfile_created_at");
        builder.Property(x => x.DeletedAt).HasColumnName("mfile_deleted_at");
        builder.Property(x => x.DeletedBy).HasColumnName("mfile_deleted_by").HasMaxLength(64);
        builder.Property(x => x.Author).HasColumnName("mfile_author").HasMaxLength(MediaLimits.AuthorMaxLength);
        builder.Property(x => x.Source).HasColumnName("mfile_source").HasMaxLength(MediaLimits.SourceMaxLength);
        builder.Property(x => x.License).HasColumnName("mfile_license").HasMaxLength(MediaLimits.LicenseMaxLength);
        builder.Property(x => x.RightsExpireOn).HasColumnName("mfile_rights_expire_on");
        builder.Property(x => x.FocalX).HasColumnName("mfile_focal_x");
        builder.Property(x => x.FocalY).HasColumnName("mfile_focal_y");
        builder.Property(x => x.DurationSeconds).HasColumnName("mfile_duration_seconds");
        builder.Property<byte[]>("RowVersion").HasColumnName("mfile_row_version").IsRowVersion().IsRequired();
        builder.Ignore(x => x.Code);

        // In the row of the file; a file of the storage has nulls here.
        builder.OwnsOne(x => x.Vimeo, vimeo =>
        {
            vimeo.ToTable("mfile_media_file");
            vimeo.WithOwner().HasForeignKey(FileId).HasConstraintName("FK_mfile_mfile_id");
            vimeo.Property<Guid>(FileId).HasColumnName("mfile_id");
            vimeo.HasKey(FileId).HasName("PK_mfile_media_file");
            vimeo.Property(v => v.VideoId).HasColumnName("mfile_vimeo_id").HasMaxLength(50);
            vimeo.Property(v => v.State).HasColumnName("mfile_vimeo_state").HasMaxLength(16)
                .HasConversion(state => state.ToString().ToLowerInvariant(), text => Enum.Parse<VimeoState>(text, true));
            vimeo.Property(v => v.Attempts).HasColumnName("mfile_vimeo_attempts");
            vimeo.Property(v => v.NextCheckAt).HasColumnName("mfile_vimeo_next_check_at");
            vimeo.HasIndex(v => v.NextCheckAt).HasFilter("[mfile_vimeo_next_check_at] IS NOT NULL").HasDatabaseName("IX_mfile_mfile_vimeo_next_check_at");
        });

        // The editorial list: newest first, a page after the last row.
        builder.HasIndex(x => new { x.CreatedAt, x.Id }).IsDescending(true, true).HasDatabaseName("IX_mfile_mfile_created_at_mfile_id");
        builder.HasQueryFilter(x => x.DeletedAt == null);

        builder.OwnsMany(x => x.Texts, texts =>
        {
            texts.ToTable("mtext_media_file_text");
            texts.WithOwner().HasForeignKey(FileId).HasConstraintName("FK_mtext_mfile_id");
            texts.Property<Guid>(FileId).HasColumnName("mfile_id");
            texts.Property<Guid>(TextId).HasColumnName("mtext_id");
            texts.HasKey(TextId).HasName("PK_mtext_media_file_text");
            texts.HasIndex(FileId, nameof(MediaFileText.Language)).IsUnique().HasDatabaseName("UQ_mtext_mfile_id_mtext_language");
            texts.Property(t => t.Language).HasColumnName("mtext_language").HasMaxLength(LanguageCode.MaxLength)
                .HasConversion(language => language.Value, text => LanguageCode.FromStored(text));
            texts.Property(t => t.Alt).HasColumnName("mtext_alt").HasMaxLength(MediaLimits.AltMaxLength);
            texts.Property(t => t.Caption).HasColumnName("mtext_caption").HasMaxLength(MediaLimits.CaptionMaxLength);
            texts.Property(t => t.Transcript).HasColumnName("mtext_transcript");
            texts.Property(t => t.SubtitlesStorageKey).HasColumnName("mtext_subtitles_storage_key").HasMaxLength(MediaKey.MaxLength);
        });
        builder.Navigation(x => x.Texts).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(x => x.Labels, labels =>
        {
            labels.ToTable("mlabl_media_file_label");
            labels.WithOwner().HasForeignKey(FileId).HasConstraintName("FK_mlabl_mfile_id");
            labels.Property<Guid>(FileId).HasColumnName("mfile_id");
            labels.Property<Guid>(LabelId).HasColumnName("mlabl_id");
            labels.HasKey(LabelId).HasName("PK_mlabl_media_file_label");
            labels.Property(l => l.Name).HasColumnName("mlabl_name").HasMaxLength(MediaLabel.MaxLength)
                .HasConversion(label => label.Value, text => MediaLabel.FromStored(text));
            labels.HasIndex(FileId, nameof(MediaFileLabel.Name)).IsUnique().HasDatabaseName("UQ_mlabl_mfile_id_mlabl_name");
            labels.HasIndex(l => l.Name).HasDatabaseName("IX_mlabl_mlabl_name");
        });
        builder.Navigation(x => x.Labels).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(x => x.Versions, versions =>
        {
            versions.ToTable("mvers_media_file_version");
            versions.WithOwner().HasForeignKey(FileId).HasConstraintName("FK_mvers_mfile_id");
            versions.Property<Guid>(FileId).HasColumnName("mfile_id");
            versions.HasKey(v => v.Id).HasName("PK_mvers_media_file_version");
            versions.Property(v => v.Id).HasColumnName("mvers_id").ValueGeneratedNever();
            versions.Property(v => v.StorageKey).HasColumnName("mvers_storage_key").HasMaxLength(MediaKey.MaxLength);
            versions.Property(v => v.ContentType).HasColumnName("mvers_content_type").HasMaxLength(100)
                .HasConversion(type => type.Value, text => MediaContentType.FromStored(text));
            versions.Property(v => v.SizeBytes).HasColumnName("mvers_size_bytes");
            versions.Property(v => v.FileName).HasColumnName("mvers_file_name").HasMaxLength(MediaLimits.FileNameMaxLength);
            versions.Property(v => v.ReplacedBy).HasColumnName("mvers_replaced_by").HasMaxLength(64);
            versions.Property(v => v.ReplacedAt).HasColumnName("mvers_replaced_at");
            versions.Property(v => v.DurationSeconds).HasColumnName("mvers_duration_seconds");
            versions.HasIndex(FileId).HasDatabaseName("IX_mvers_mfile_id");
        });
        builder.Navigation(x => x.Versions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
