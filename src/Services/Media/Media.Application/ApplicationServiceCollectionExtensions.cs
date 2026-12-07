using Microsoft.Extensions.DependencyInjection;

namespace Media.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MediaApplication).Assembly));
        return services;
    }
}
