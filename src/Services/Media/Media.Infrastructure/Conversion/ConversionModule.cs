using Media.Application;
using Media.Application.Ports;
using Media.Infrastructure.Vimeo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Conversion;

public static class ConversionModule
{
    /// <summary>Only for the worker: the API neither converts nor has ffmpeg in its image.</summary>
    public static IServiceCollection AddConversion(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<FfmpegOptions>().Bind(configuration.GetSection(FfmpegOptions.Section)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<WorkerOptions>().Bind(configuration.GetSection(WorkerOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => o.AreTimesPositive, "Czasy w sekcji Worker muszą być dłuższe od zera.")
            .ValidateOnStart();
        services.AddSingleton(sp =>
        {
            var worker = sp.GetRequiredService<IOptions<WorkerOptions>>().Value;
            return new WorkerSettings(worker.StatusCheckInterval, worker.RetryDelay, worker.MaxAttempts, worker.ConversionTimeout,
                sp.GetRequiredService<IOptions<VimeoOptions>>().Value.AbandonedUploadAfter);
        });
        services.AddSingleton<IAudioConverter, FfmpegAudioConverter>();
        return services;
    }
}
