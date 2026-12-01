namespace Materials.Activity.Application.Features.Completion;

/// <summary>Zapis przegrał współbieżność przy każdej próbie; bez wyjątku wewnętrznego (komunikat SQL zawiera wartości klucza).</summary>
public sealed class ActivityRetriesExhaustedException() : Exception("Zapis aktywności nie powiódł się z powodu współbieżności.");
