namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Komenda albo zapytanie, które wolno wykonać bez uwierzytelnionego użytkownika: <c>AuthorizationBehavior</c> pomija wtedy
/// wszystkie sprawdzenia, także <see cref="RequiresScopeAttribute"/>. Każde żądanie ma jedno z tych dwóch oznaczeń (test
/// architektury); serwis nie ma dziś żądań otwartych.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class AllowAnonymousRequestAttribute : Attribute;
