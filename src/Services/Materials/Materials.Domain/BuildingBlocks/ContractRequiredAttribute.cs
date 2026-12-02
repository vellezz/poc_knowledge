namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Znacznik kontraktu (bez zachowania, tylko BCL — dlatego we wspólnych blokach, z których mogą korzystać i aplikacja,
/// i API).
/// Pole żądania (ciała), którego serwis naprawdę wymaga — jego brak kończy się błędem walidacji (422) albo 400. Tylko
/// takie pola są wymagane w kontrakcie OpenAPI (<c>Materials.Api.Http.OpenApiSetup</c>); pozostałe pola żądań są
/// opcjonalne, nawet gdy typ w C# jest nienullowalny (brak listy to pusta lista, brak flagi to <c>false</c>). Nikt nie
/// waliduje na podstawie tego atrybutu — walidację robi aplikacja, a test kontraktu sprawdza, że oba się zgadzają.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ContractRequiredAttribute : Attribute;
