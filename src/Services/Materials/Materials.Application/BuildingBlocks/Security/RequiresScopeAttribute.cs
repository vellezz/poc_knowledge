namespace Materials.Application.BuildingBlocks.Security;

/// <summary>Zakres tokenu wymagany do wykonania komendy albo zapytania; sprawdza go <c>AuthorizationBehavior</c>.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RequiresScopeAttribute(string scope) : Attribute
{
    public string Scope { get; } = scope;
}
