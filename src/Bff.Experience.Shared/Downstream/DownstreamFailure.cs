namespace Bff.Experience.Shared.Downstream;

/// <summary>Rodzaj awarii wywołania serwisu (<see cref="DownstreamExceptionHandler.Classify"/>).</summary>
public enum DownstreamFailure
{
    /// <summary>Nie awaria wywołania serwisu (zostaje dla domyślnej obsługi wyjątków).</summary>
    None,

    /// <summary>Przekroczony czas próby albo całości → 504 <c>downstream.timeout</c>.</summary>
    Timeout,

    /// <summary>Brak połączenia albo otwarty wyłącznik → 503 <c>downstream.unavailable</c>.</summary>
    Unavailable,

    /// <summary>Ciało odpowiedzi ponad limit buforowania → 502 <c>downstream.response_too_large</c>.</summary>
    ResponseTooLarge,
}
