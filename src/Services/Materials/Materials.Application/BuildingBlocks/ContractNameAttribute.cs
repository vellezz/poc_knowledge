namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Znacznik kontraktu: jawna nazwa schematu OpenAPI typu odpowiedzi, którego nazwa C# powtarza się w serwisie (np.
/// <c>PersonDto</c> słownika i czytelnika). Nazwa schematu nie zależy wtedy od przestrzeni nazw ani układu katalogów.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ContractNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
