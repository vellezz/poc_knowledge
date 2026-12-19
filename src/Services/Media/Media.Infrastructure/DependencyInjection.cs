using Media.Application.Ports;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Storage;
using Media.Infrastructure.Vimeo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Media.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<MediaDbContext>((sp, options) => MediaDbContext.Configure(options, ConnectionString(sp)));
        services.AddScoped<IMediaFileRepository, MediaFileRepository>();
        services.AddStorage(configuration);
        services.AddVimeo(configuration);
        return services;
    }

    private static string ConnectionString(IServiceProvider sp)
        => sp.GetRequiredService<IConfiguration>().GetConnectionString("Media")
           ?? throw new InvalidOperationException("Brak ConnectionStrings:Media.");
}
