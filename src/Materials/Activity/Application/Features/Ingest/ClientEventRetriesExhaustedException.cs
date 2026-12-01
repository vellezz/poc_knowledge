namespace Materials.Activity.Application.Features.Ingest;

/// <summary>
/// Zdarzenie przegrało współbieżność przy każdej z ograniczonej liczby prób. Celowo bez wyjątku wewnętrznego
/// i bez szczegółów: komunikat SQL Servera zawiera wartości klucza (identyfikatory użytkownika i materiału).
/// </summary>
public sealed class ClientEventRetriesExhaustedException() : Exception("Zdarzenie klienta nie zostało zapisane z powodu współbieżności.");
