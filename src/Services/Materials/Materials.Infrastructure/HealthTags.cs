namespace Materials.Infrastructure;

/// <summary>Znaczniki sprawdzeń zdrowia rejestrowanych przez <see cref="DependencyInjection.AddInfrastructure"/> (te same w Api i Workerze).</summary>
public static class HealthTags
{
    /// <summary>
    /// Zależność, bez której proces nie obsłuży pracy — wyłącznie SQL Server (baza modelu zapisu i odczytu); sprawdzana
    /// przez <c>/health/ready</c>. Broker i Meilisearch jej nie mają: zapisy idą do outboxa, a bez silnika nie działa tylko
    /// wyszukiwanie. Wartość celowo inna niż domyślne znaczniki bibliotek (np. „ready” MassTransit).
    /// </summary>
    public const string Ready = "materials-readiness";
}
