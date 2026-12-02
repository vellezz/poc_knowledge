namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Rola procesu w dostarczaniu outboxa: każdy proces zapisuje wiadomości do outboxa, ale na brokera wysyła je tylko jeden
/// rodzaj procesu. Api zapisuje i nie wysyła — skalowanie Api nie mnoży pracy dostarczania, a czas odpowiedzi nie zależy od
/// brokera. Po restarcie Workera dostarczanie rusza samo, bo zaległe wiadomości są w bazie.
/// </summary>
public enum OutboxDelivery
{
    /// <summary>Proces zapisuje wiadomości do outboxa, ale ich nie wysyła (Api).</summary>
    Disabled,

    /// <summary>Proces uruchamia też usługę dostarczania zatwierdzonych wiadomości outboxa na brokera (Worker).</summary>
    Enabled,
}
