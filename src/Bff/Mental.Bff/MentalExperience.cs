namespace Mental.Bff;

/// <summary>
/// Experience tego BFF-a — stała hosta, nie konfiguracja i nie część żądania. BFF podaje ją serwisowi jako
/// <c>experience</c> w każdym wywołaniu; klient nie ma jak jej zmienić (kontrolery nie przyjmują takiego parametru).
/// </summary>
public static class MentalExperience
{
    public const string Code = "mental";
}
