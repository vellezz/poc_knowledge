using Media.Application.Features;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(MediaApplication).Assembly);
            cfg.TypeEvaluator = type => type != typeof(ProcessVimeoFileHandler); // needs ffmpeg, which only the worker has
        });
        services.AddScoped<MediaFileRemover>();
        return services;
    }

    public static IServiceCollection AddVimeoProcessing(this IServiceCollection services)
        => services.AddTransient<IRequestHandler<ProcessVimeoFileCommand, bool>, ProcessVimeoFileHandler>();
}
