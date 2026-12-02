using Materials.Application.Library.Ports;
using Materials.Infrastructure.ContextMap;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence.Catalog;
using Materials.Infrastructure.Persistence.Library;
using Materials.Infrastructure.Search;

namespace Materials.Infrastructure;

/// <summary>Składanie warstwy infrastruktury dla hosta: bazy obu kontekstów, moduły, port między kontekstami, outbox, transport i wyszukiwanie.</summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Rejestruje infrastrukturę serwisu. Konteksty EF biorą połączenie <c>ConnectionStrings:Materials</c> (jedna baza obu
    /// kontekstów); transport zdarzeń wybiera <c>Events:Transport</c> (<c>none</c>|<c>rabbitmq</c>).
    /// </summary>
    public static IServiceCollection AddMaterialsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<CatalogDbContext>((sp, options) =>
            CatalogDbContext.Configure(options, ConnectionString(sp)));
        services.AddDbContext<ActivityDbContext>((sp, options) =>
            ActivityDbContext.Configure(options, ConnectionString(sp)));
        services.AddCatalogWriteModel();

        services.AddCatalogModule();
        services.AddActivityModule();
        services.AddScoped<ICatalogFacts, CatalogFacts>(); // port Aktywności nad danymi Katalogu
        services.AddOutbox(configuration);
        services.AddMessaging(configuration, ActivityModule.MessagingConsumers);
        services.AddSearch(configuration);
        return services;
    }

    private static string ConnectionString(IServiceProvider sp)
        => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
           ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");
}
