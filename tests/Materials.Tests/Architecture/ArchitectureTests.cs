using Materials.Contracts;
using static Materials.Tests.Architecture.TypeDependencies;

namespace Materials.Tests.Architecture;

/// <summary>
/// Reguły zależności serwisu po przestrzeniach nazw (plan przebudowy, Global Constraints). Reguły jeszcze niespełnione
/// są pominięte z nazwą zadania, które je włącza; ich bieżące naruszenia są w <c>known-violations.md</c>.
/// Zmienna środowiskowa <c>MATERIALS_ARCH_REPORT</c> z katalogiem uruchamia także reguły pominięte i zapisuje tam
/// listę naruszeń każdej reguły (<c>&lt;reguła&gt;.txt</c>).
/// </summary>
public class ArchitectureTests
{
    private const string Catalog = "Materials.Catalog";
    private const string Activity = "Materials.Activity";
    private const string Markup = "Materials.Catalog.Domain.Markup";
    private const string SharedDomain = "Materials.Shared.Domain";

    /// <summary>Szkielety, których nie wolno używać w Markup.</summary>
    private static readonly string[] MarkupForbiddenFrameworks =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "MediatR", "Meilisearch"];

    private static TypeDependencies Service => Of(typeof(Program).Assembly);

    public static string? ReportDirectory => Environment.GetEnvironmentVariable("MATERIALS_ARCH_REPORT");

    public static bool ReportRequested => ReportDirectory is not null;

    [Fact]
    public void Catalog_and_Activity_do_not_reference_each_other()
        => Check(nameof(Catalog_and_Activity_do_not_reference_each_other),
            Service.Violations(ns => IsIn(ns, Catalog), ns => IsIn(ns, Activity))
                .Concat(Service.Violations(ns => IsIn(ns, Activity), ns => IsIn(ns, Catalog)))
                .ToList());

    [Fact]
    public void Markup_depends_on_no_framework_and_no_other_service_namespace()
        => Check(nameof(Markup_depends_on_no_framework_and_no_other_service_namespace),
            Service.Violations(ns => IsIn(ns, Markup),
                ns => MarkupForbiddenFrameworks.Any(f => IsIn(ns, f)) || (IsIn(ns, "Materials") && !IsIn(ns, Markup))));

    [Fact]
    public void Contracts_reference_no_other_project()
        => Check(nameof(Contracts_reference_no_other_project),
            typeof(ContentPublished).Assembly.GetReferencedAssemblies()
                .Select(a => a.Name!)
                .Where(name => name == "Materials" || name.StartsWith("Materials.", StringComparison.Ordinal))
                .ToList());

    [Fact]
    public void Catalog_domain_depends_only_on_BCL_and_shared_domain()
        => Check(nameof(Catalog_domain_depends_only_on_BCL_and_shared_domain), DomainViolations(Catalog));

    [Fact]
    public void Activity_domain_depends_only_on_BCL_and_shared_domain()
        => Check(nameof(Activity_domain_depends_only_on_BCL_and_shared_domain), DomainViolations(Activity));

    [Fact(Skip = "enabled in R2", SkipUnless = nameof(ReportRequested))]
    public void Catalog_application_does_not_depend_on_infrastructure_or_api()
        => Check(nameof(Catalog_application_does_not_depend_on_infrastructure_or_api), ApplicationViolations(Catalog));

    [Fact(Skip = "enabled in R3", SkipUnless = nameof(ReportRequested))]
    public void Activity_application_does_not_depend_on_infrastructure_or_api()
        => Check(nameof(Activity_application_does_not_depend_on_infrastructure_or_api), ApplicationViolations(Activity));

    [Fact]
    public void Catalog_api_depends_only_on_application()
        => Check(nameof(Catalog_api_depends_only_on_application), ApiViolations(Catalog));

    [Fact]
    public void Activity_api_depends_only_on_application()
        => Check(nameof(Activity_api_depends_only_on_application), ApiViolations(Activity));

    /// <summary>
    /// Domena zależy tylko od BCL (<c>System.*</c>), własnej domeny i <c>Materials.Shared.Domain</c>. Wyjątek: Markdig,
    /// parser, na którym stoi <c>Catalog.Domain.Markup</c>. Pusta przestrzeń to typy pomocnicze kompilatora.
    /// </summary>
    private static List<string> DomainViolations(string context)
        => Service.Violations(ns => IsIn(ns, context + ".Domain"),
            ns => !(ns.Length == 0 || IsIn(ns, "System") || IsIn(ns, "Markdig")
                    || IsIn(ns, context + ".Domain") || IsIn(ns, SharedDomain)))
            .ToList();

    /// <summary>Aplikacja nie zależy od infrastruktury ani API własnego kontekstu.</summary>
    private static List<string> ApplicationViolations(string context)
        => Service.Violations(ns => IsIn(ns, context + ".Application"),
            ns => IsIn(ns, context + ".Infrastructure") || IsIn(ns, context + ".Api"))
            .ToList();

    /// <summary>API zależy od aplikacji (<c>ISender</c> i mapowanie HTTP), nie od domeny ani infrastruktury kontekstu.</summary>
    private static List<string> ApiViolations(string context)
        => Service.Violations(ns => IsIn(ns, context + ".Api"),
            ns => IsIn(ns, context + ".Domain") || IsIn(ns, context + ".Infrastructure"))
            .ToList();

    private static void Check(string rule, IReadOnlyList<string> violations)
    {
        if (ReportDirectory is { } directory)
            File.WriteAllLines(Path.Combine(directory, rule + ".txt"), violations);

        violations.Should().BeEmpty();
    }
}
