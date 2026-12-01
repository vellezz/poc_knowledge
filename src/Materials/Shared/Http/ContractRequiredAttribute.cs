namespace Materials.Shared.Http;

/// <summary>
/// Pole żądania, którego serwis naprawdę wymaga, choć w typie jest nullowalne (żeby brak dało się odróżnić od wartości
/// domyślnej i zgłosić własnym kodem błędu). OpenAPI pokazuje je jako wymagane i nienullowalne
/// (<see cref="OpenApiSetup"/>); MVC niczego na tej podstawie nie waliduje.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ContractRequiredAttribute : Attribute;
