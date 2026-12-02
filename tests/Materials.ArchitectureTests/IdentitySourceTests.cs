using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Materials.ArchitectureTests;

/// <summary>
/// Granica BFF ↔ serwis (R4): uprawnienia wyłącznie z zakresów, język wyłącznie z parametru. Żaden kod serwisu nie
/// czyta ról (claim <c>role</c>, <c>IsInRole</c>, polityki ról), claimu <c>experience</c>, zakresu <c>materials.internal</c>
/// ani nagłówków <c>Accept-Language</c> i <c>If-None-Match</c> (ETag odczytów liczy BFF).
/// </summary>
public class IdentitySourceTests
{
    /// <summary>Zestawy z kodem serwisu (worker nie ma jeszcze własnego kodu poza hostem).</summary>
    private static readonly string[] ServicePaths =
    [
        typeof(Materials.Domain.MaterialsDomain).Assembly.Location,
        typeof(Materials.Application.MaterialsApplication).Assembly.Location,
        typeof(Materials.Infrastructure.InfrastructureServiceCollectionExtensions).Assembly.Location,
        typeof(Program).Assembly.Location,
    ];

    /// <summary>Metody, przez które kod czytałby role albo <c>Accept-Language</c>.</summary>
    private static readonly (string Type, string Method)[] ForbiddenCalls =
    [
        ("System.Security.Claims.ClaimsPrincipal", "IsInRole"),
        ("System.Security.Claims.ClaimsIdentity", "get_RoleClaimType"),
        ("Microsoft.IdentityModel.Tokens.TokenValidationParameters", "set_RoleClaimType"),
        ("Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder", "RequireRole"),
        ("Microsoft.AspNetCore.Authorization.AuthorizeAttribute", "set_Roles"),
        ("Microsoft.AspNetCore.Http.IHeaderDictionary", "get_AcceptLanguage"),
        ("Microsoft.AspNetCore.Http.Headers.RequestHeaders", "get_AcceptLanguage"),
        ("Microsoft.AspNetCore.Http.IHeaderDictionary", "get_IfNoneMatch"),
        ("Microsoft.AspNetCore.Http.Headers.RequestHeaders", "get_IfNoneMatch"),
        ("Microsoft.AspNetCore.Localization.RequestLocalizationOptions", ".ctor"),
    ];

    /// <summary>
    /// Teksty, którymi kod sięgałby po claim roli albo nagłówek języka. Nazwa claimu porównywana dokładnie (właściwość EF
    /// <c>Role</c> osoby w materiale to co innego), nagłówek bez wielkości liter.
    /// </summary>
    private static bool IsForbiddenLiteral(string text)
        => text is "role" or "roles" or "http://schemas.microsoft.com/ws/2008/06/identity/claims/role" or "materials.internal"
           || string.Equals(text, "Accept-Language", StringComparison.OrdinalIgnoreCase)
           || string.Equals(text, "If-None-Match", StringComparison.OrdinalIgnoreCase);

    /// <summary>Metody, którymi kod czyta claimy tokenu (z nazwą claimu jako argumentem).</summary>
    private static readonly string[] ClaimReaders = ["FindFirst", "FindAll", "FindFirstValue", "HasClaim", "RequireClaim"];

    [Fact]
    public void No_service_code_calls_role_or_accept_language_apis()
        => Instructions()
            .Where(i => i.Instruction.Operand is MethodReference m
                        && ForbiddenCalls.Contains((m.DeclaringType.FullName, m.Name)))
            .Select(i => $"{i.Method} -> {((MethodReference)i.Instruction.Operand).FullName}")
            .Distinct()
            .Should().BeEmpty();

    /// <summary>Experience to parametr żądania, nie claim: żadna metoda nie czyta claimu o nazwie <c>experience</c>.</summary>
    [Fact]
    public void No_service_code_reads_an_experience_claim()
        => Instructions()
            .GroupBy(i => i.Method)
            .Where(m => m.Any(i => i.Instruction.OpCode == OpCodes.Ldstr && (string)i.Instruction.Operand == "experience")
                        && m.Any(i => i.Instruction.Operand is MethodReference called && ClaimReaders.Contains(called.Name)))
            .Select(m => m.Key)
            .Should().BeEmpty();

    [Fact]
    public void No_service_code_reads_the_accept_language_or_if_none_match_header_field()
        => Instructions()
            .Where(i => i.Instruction.Operand is FieldReference f && f.Name is "AcceptLanguage" or "IfNoneMatch")
            .Select(i => i.Method)
            .Distinct()
            .Should().BeEmpty();

    [Fact]
    public void No_service_code_names_a_role_claim_or_the_accept_language_header()
        => Instructions()
            .Where(i => i.Instruction.OpCode == OpCodes.Ldstr
                        && IsForbiddenLiteral((string)i.Instruction.Operand))
            .Select(i => $"{i.Method}: \"{i.Instruction.Operand}\"")
            .Distinct()
            .Should().BeEmpty();

    [Fact]
    public void The_check_finds_a_forbidden_literal_and_call()
    {
        // Samokontrola: zestaw testów (ten sam skaner) zawiera zakazane wywołanie i tekst w metodzie poniżej.
        using var module = ModuleDefinition.ReadModule(typeof(IdentitySourceTests).Assembly.Location);
        var probe = module.Types.Single(t => t.Name == nameof(IdentitySourceTests)).NestedTypes.Single(t => t.Name == nameof(Probe));
        var instructions = probe.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).ToList();

        instructions.Should().Contain(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "Accept-Language");
        instructions.Where(i => i.Operand is MethodReference { Name: "IsInRole" }).Should().NotBeEmpty();
        instructions.Should().Contain(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "experience");
        instructions.Where(i => i.Operand is MethodReference { Name: "FindFirst" }).Should().NotBeEmpty();
    }

    private static readonly Lazy<List<(string Method, Instruction Instruction)>> ServiceInstructions = new(() => [.. ServicePaths.SelectMany(ReadInstructions)]);

    private static List<(string Method, Instruction Instruction)> ReadInstructions(string path)
    {
        // Moduł czytany w całości od razu, więc instrukcje i ich operandy są dostępne po zamknięciu pliku.
        using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { ReadingMode = ReadingMode.Immediate });
        // Tylko kod serwisu: bez typów generowanych do zestawu przez generatory frameworka (np. pamięć komentarzy XML dla OpenAPI).
        return [.. module.GetTypes()
            .Where(t => Outermost(t).Namespace.StartsWith("Materials", StringComparison.Ordinal) || Outermost(t).Namespace.Length == 0)
            .SelectMany(t => t.Methods.Where(m => m.HasBody))
            .SelectMany(m => m.Body.Instructions.Select(i => (m.FullName, i)))];
    }

    private static List<(string Method, Instruction Instruction)> Instructions() => ServiceInstructions.Value;

    private static TypeDefinition Outermost(TypeDefinition type) => type.DeclaringType is { } parent ? Outermost(parent) : type;

    private static class Probe
    {
        public static bool Uses(System.Security.Claims.ClaimsPrincipal user, IDictionary<string, string> headers)
            => user.IsInRole("operator") || headers.ContainsKey("Accept-Language") || user.FindFirst("experience") is not null;
    }
}
