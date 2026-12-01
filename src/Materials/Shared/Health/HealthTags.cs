namespace Materials.Shared.Health;

/// <summary>Znaczniki sprawdzeń zdrowia.</summary>
public static class HealthTags
{
    /// <summary>Zależność potrzebna do obsługi ruchu (SQL Server, broker, Meilisearch) — sprawdzana przez <c>/health/ready</c>.</summary>
    public const string Ready = "ready";
}
