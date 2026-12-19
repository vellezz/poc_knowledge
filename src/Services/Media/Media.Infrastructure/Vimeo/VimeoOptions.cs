using System.ComponentModel.DataAnnotations;

namespace Media.Infrastructure.Vimeo;

public sealed class VimeoOptions
{
    public const string Section = "Vimeo";

    [Required]
    public Uri BaseAddress { get; set; } = new("https://api.vimeo.com");

    /// <summary>Scopes: public, private, upload, edit, delete, video_files. Without it Vimeo is off.</summary>
    public string? AccessToken { get; set; }

    [Required]
    public string PrivacyView { get; set; } = "nobody";

    [Required]
    public string PrivacyEmbed { get; set; } = "private";

    [Range(1, long.MaxValue)]
    public long MaxVideoBytes { get; set; } = 5_368_709_120;

    /// <summary>The largest rendition of a video in the offline package; the shorter side counts.</summary>
    [Range(1, int.MaxValue)]
    public int DownloadMaxHeight { get; set; } = 720;

    /// <summary>The part of the life of a link in which it is given again instead of asking Vimeo.</summary>
    [Range(0.0, 1.0)]
    public double LinkCacheFraction { get; set; } = 0.5;

    /// <summary>After this time a video whose file never arrived is removed.</summary>
    public TimeSpan AbandonedUploadAfter { get; set; } = TimeSpan.FromDays(1);
}
