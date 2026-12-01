namespace Materials.Shared.Health;

/// <summary>Znaczniki sprawdzeń zdrowia.</summary>
public static class HealthTags
{
    /// <summary>
    /// Zależność, bez której serwis nie obsłuży ruchu — wyłącznie SQL Server (baza obu kontekstów); sprawdzana przez
    /// <c>/health/ready</c>. Broker i Meilisearch jej nie mają: zapisy idą do outboxa, a bez silnika nie działa tylko
    /// wyszukiwanie. Wartość celowo inna niż domyślne znaczniki bibliotek (np. „ready” MassTransit).
    /// </summary>
    public const string Ready = "materials-readiness";
}
