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

    /// <summary>
    /// Aplikacja katalogu (R2b): bez infrastruktury i API kontekstu, a także bez EF Core i klienta SQL — zapytania strony odczytu
    /// mają handlery w <c>Catalog.Infrastructure.Queries</c>, komendy pracują na repozytoriach i jednostce pracy.
    /// </summary>
    [Fact]
    public void Catalog_application_does_not_depend_on_infrastructure_or_api()
        => Check(nameof(Catalog_application_does_not_depend_on_infrastructure_or_api),
            Service.Violations(ns => IsIn(ns, Catalog + ".Application"),
                ns => IsIn(ns, Catalog + ".Infrastructure") || IsIn(ns, Catalog + ".Api") || IsPersistenceFramework(ns)));

    /// <summary>
    /// Aplikacja Aktywności (R3): bez infrastruktury i API kontekstu, bez EF Core i klienta SQL — zapisy przez repozytoria
    /// i jednostkę pracy, odczyty przez port <c>IActivityReader</c> z implementacją w <c>Activity.Infrastructure.Queries</c>.
    /// </summary>
    [Fact]
    public void Activity_application_does_not_depend_on_infrastructure_or_api()
        => Check(nameof(Activity_application_does_not_depend_on_infrastructure_or_api),
            Service.Violations(ns => IsIn(ns, Activity + ".Application"),
                ns => IsIn(ns, Activity + ".Infrastructure") || IsIn(ns, Activity + ".Api") || IsPersistenceFramework(ns)));

    /// <summary>
    /// <c>ContextMap</c> składa konteksty wyłącznie przez ich powierzchnię aplikacji (porty, zapytania, DTO): bez infrastruktury
    /// któregokolwiek kontekstu i bez EF Core / klienta SQL. Razem z <see cref="Catalog_and_Activity_do_not_reference_each_other"/>
    /// znaczy to, że Aktywność pyta Katalog tylko przez <c>ContextMap</c> i aplikację Katalogu.
    /// </summary>
    [Fact]
    public void ContextMap_depends_on_no_infrastructure()
        => Check(nameof(ContextMap_depends_on_no_infrastructure),
            Service.Violations(ns => IsIn(ns, "Materials.ContextMap"),
                ns => IsIn(ns, Catalog + ".Infrastructure") || IsIn(ns, Activity + ".Infrastructure") || IsPersistenceFramework(ns)));

    /// <summary>
    /// Strona zapisu katalogu (R2a): handlery komend (<c>*Handler</c>; odczyty zostają w <c>*RequestHandlers</c> do R2b), ich
    /// pomocnicy i tłumacze zdarzeń nie znają EF Core, klienta SQL ani infrastruktury i API kontekstu — dane tylko przez
    /// repozytoria, katalog odwołań i jednostkę pracy.
    /// </summary>
    [Fact]
    public void Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure()
        => Check(nameof(Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure),
            Service.Types.Values
                .Where(t => IsIn(t.Namespace, Catalog + ".Application") && IsWriteSide(t.FullName))
                .Select(t => (t.FullName, Offending: t.Dependencies.Select(d => d.Namespace).Where(IsPersistenceOrOuterLayer).Distinct().Order(StringComparer.Ordinal).ToList()))
                .Where(t => t.Offending.Count > 0)
                .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
                .ToList());

    /// <summary>
    /// Handlery komend na potoku (etap D): transakcję, zapis jednostki pracy i rozpoznawanie przegranej współbieżności ma
    /// wyłącznie <c>TransactionBehavior</c>. Handler zna repozytoria, usługi domenowe i zegar — nie zna jednostki pracy,
    /// transakcji, błędów trwałości ani typów dostępu do danych.
    /// </summary>
    [Fact]
    public void Pipeline_command_handlers_leave_transactions_saving_and_conflicts_to_the_pipeline()
    {
        var handlers = Service.Types.Values.Where(t => t.Dependencies.Any(d => d.FullName.StartsWith(PipelineHandler, StringComparison.Ordinal))).ToList();

        handlers.Select(t => t.FullName).Should().Contain(
        [
            Catalog + ".Application.Features.Workflow.SubmitVersionForReviewHandler", Catalog + ".Application.Features.Workflow.ApproveVersionHandler",
            Catalog + ".Application.Features.Workflow.RejectVersionHandler", Catalog + ".Application.Features.Workflow.SendVersionBackToDraftHandler",
            Catalog + ".Application.Features.Workflow.PublishVersionHandler", Catalog + ".Application.Features.Workflow.WithdrawVersionHandler",
        ]);
        Check(nameof(Pipeline_command_handlers_leave_transactions_saving_and_conflicts_to_the_pipeline),
            handlers
                .Select(t => (t.FullName, Offending: t.Dependencies.Where(d => IsTransactionMechanics(d.FullName, d.Namespace)).Select(d => d.FullName).Distinct().Order(StringComparer.Ordinal).ToList()))
                .Where(t => t.Offending.Count > 0)
                .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
                .ToList());
    }

    private const string PipelineHandler = "Materials.Shared.Application.Pipeline.ICommandHandler";

    private static bool IsTransactionMechanics(string fullName, string ns)
        => fullName.StartsWith("Materials.Shared.Application.IUnitOfWork", StringComparison.Ordinal)
           || fullName == "Materials.Shared.Application.IPersistenceErrors"
           || fullName.EndsWith("UnitOfWork", StringComparison.Ordinal)
           || IsPersistenceFramework(ns) || IsIn(ns, "System.Transactions") || IsIn(ns, "System.Data");

    /// <summary>Komendy potoku są obsługiwane przez handlery potoku (a nie zwykłe handlery MediatR z własną transakcją).</summary>
    [Fact]
    public void Every_pipeline_command_has_a_pipeline_handler()
    {
        var assembly = typeof(Program).Assembly;
        var commands = assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(Materials.Shared.Application.Pipeline.ICommand).IsAssignableFrom(t)).ToList();
        var handled = assembly.GetTypes()
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Materials.Shared.Application.Pipeline.ICommandHandler<,>))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        commands.Should().NotBeEmpty();
        Check(nameof(Every_pipeline_command_has_a_pipeline_handler), [.. commands.Where(c => !handled.Contains(c)).Select(c => c.FullName!)]);
    }

    /// <summary>
    /// Porty domeny (interfejsy w <c>*.Domain</c>: repozytoria, katalog odwołań) implementuje wyłącznie infrastruktura własnego
    /// kontekstu; same porty i usługi domenowe, które z nich korzystają, podlegają regule czystości domeny.
    /// </summary>
    [Theory]
    [InlineData(Catalog)]
    [InlineData(Activity)]
    public void Domain_ports_are_implemented_only_by_the_infrastructure_of_their_context(string context)
    {
        var types = typeof(Program).Assembly.GetTypes();
        var ports = types.Where(t => t.IsInterface && t.Namespace is { } ns && IsIn(ns, context + ".Domain")).ToHashSet();

        ports.Should().NotBeEmpty();
        Check(nameof(Domain_ports_are_implemented_only_by_the_infrastructure_of_their_context) + "_" + context,
            [.. types
                .Where(t => t is { IsClass: true, Namespace: not null } && !IsIn(t.Namespace, context + ".Domain") && !IsIn(t.Namespace, context + ".Infrastructure"))
                .Where(t => t.GetInterfaces().Any(i => ports.Contains(i.IsGenericType ? i.GetGenericTypeDefinition() : i)))
                .Select(t => t.FullName!)]);
    }

    /// <summary>Potok komend i pozostałe wspólne abstrakcje aplikacji nie znają EF Core, klienta SQL ani hosta HTTP.</summary>
    [Fact]
    public void Shared_application_depends_on_no_persistence_framework_and_no_host()
        => Check(nameof(Shared_application_depends_on_no_persistence_framework_and_no_host),
            Service.Violations(ns => IsIn(ns, "Materials.Shared.Application"), ns => IsPersistenceFramework(ns) || IsIn(ns, "Microsoft.AspNetCore")));

    private static readonly string[] WriteSideHelpers =
        ["DraftSave", "DraftFailures", "ReferenceChecks", "DictionaryChecks", "VersionCommandValidator", "CourseCommandValidator", "TransitionTarget", "ICatalogUnitOfWork"];

    private static bool IsWriteSide(string fullName)
    {
        var name = fullName[(fullName.LastIndexOf('.') + 1)..].Split('`')[0];
        return name.EndsWith("Handler", StringComparison.Ordinal) || WriteSideHelpers.Contains(name)
            || fullName.StartsWith(Catalog + ".Application.IntegrationEvents.", StringComparison.Ordinal);
    }

    private static bool IsPersistenceOrOuterLayer(string ns)
        => IsPersistenceFramework(ns) || IsIn(ns, Catalog + ".Infrastructure") || IsIn(ns, Catalog + ".Api");

    private static bool IsPersistenceFramework(string ns)
        => IsIn(ns, "Microsoft.EntityFrameworkCore") || IsIn(ns, "Microsoft.Data.SqlClient");

    /// <summary>Wspólne bloki serwisu (<c>Materials.Shared.*</c>) nie znają żadnego kontekstu; to, co należy do kontekstu, żyje w nim albo w <c>ContextMap</c>.</summary>
    [Fact]
    public void Shared_depends_on_no_context()
        => Check(nameof(Shared_depends_on_no_context),
            Service.Violations(ns => IsIn(ns, "Materials.Shared"), ns => IsIn(ns, Catalog) || IsIn(ns, Activity) || IsIn(ns, "Materials.ContextMap")));

    /// <summary>
    /// MassTransit i klient RabbitMQ (R5) tylko w infrastrukturze komunikatów (<c>Materials.Shared.Messaging</c>) i w klasach
    /// konsumentów (<c>*Consumer</c> w <c>Materials.&lt;Kontekst&gt;.Infrastructure.Messaging</c>); reszta serwisu zna port
    /// <c>IEventTransport</c> i komendy.
    /// </summary>
    [Fact]
    public void MassTransit_is_used_only_by_the_messaging_infrastructure_and_consumer_classes()
        => Check(nameof(MassTransit_is_used_only_by_the_messaging_infrastructure_and_consumer_classes),
            Service.Types.Values
                .Where(t => !IsIn(t.Namespace, "Materials.Shared.Messaging") && !IsConsumer(t))
                .Select(t => (t.FullName, Offending: t.Dependencies.Where(d => IsMessagingFramework(d.Namespace)).Select(d => d.FullName).Order(StringComparer.Ordinal).ToList()))
                .Where(t => t.Offending.Count > 0)
                .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
                .ToList());

    /// <summary>Domena i aplikacja (kontekstów i wspólne) nie wiedzą o magistrali: ani MassTransit/RabbitMQ, ani <c>Shared.Messaging</c>.</summary>
    [Fact]
    public void Domain_and_application_know_nothing_of_messaging()
        => Check(nameof(Domain_and_application_know_nothing_of_messaging),
            Service.Violations(
                ns => new[] { Catalog + ".Domain", Catalog + ".Application", Activity + ".Domain", Activity + ".Application", SharedDomain, "Materials.Shared.Application" }
                    .Any(layer => IsIn(ns, layer)),
                ns => IsMessagingFramework(ns) || IsIn(ns, "Materials.Shared.Messaging")).ToList());

    /// <summary>
    /// Zaliczenie quizu przychodzi wyłącznie z magistrali: komenda systemowa <c>RecordQuizCompletion</c> (użytkownik z treści
    /// wiadomości, bez tokenu) nie jest osiągalna z żadnego API HTTP.
    /// </summary>
    [Fact]
    public void System_initiated_commands_are_not_reachable_from_http()
        => Check(nameof(System_initiated_commands_are_not_reachable_from_http),
            Service.Types.Values
                .Where(t => t.Namespace.Split('.').Contains("Api"))
                .Where(t => t.Dependencies.Any(d => d.FullName == typeof(Materials.Activity.Application.Features.Completion.RecordQuizCompletion).FullName))
                .Select(t => t.FullName)
                .ToList());

    private static bool IsMessagingFramework(string ns) => IsIn(ns, "MassTransit") || IsIn(ns, "RabbitMQ");

    private static bool IsConsumer(TypeDependencies.TypeInfo type)
        => type.FullName.EndsWith("Consumer", StringComparison.Ordinal)
           && (IsIn(type.Namespace, Catalog + ".Infrastructure.Messaging") || IsIn(type.Namespace, Activity + ".Infrastructure.Messaging"));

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

    /// <summary>
    /// API <c>ContextMap</c> (odczyty „moje”) składa oba konteksty tylko przez ich aplikację i filtr kontekstu czytelnika
    /// z API Katalogu — bez domeny i infrastruktury kontekstów.
    /// </summary>
    [Fact]
    public void ContextMap_api_depends_only_on_application_and_http_helpers()
        => Check(nameof(ContextMap_api_depends_only_on_application_and_http_helpers),
            Service.Violations(ns => IsIn(ns, "Materials.ContextMap.Api"),
                ns => !(IsAllowedForApi(ns) || IsIn(ns, "Materials.ContextMap.Api") || IsIn(ns, "Materials.ContextMap.Features")
                        || IsIn(ns, Catalog + ".Application") || IsIn(ns, Activity + ".Application") || IsIn(ns, Catalog + ".Api"))));

    /// <summary>
    /// API zależy tylko od aplikacji własnego kontekstu (<c>ISender</c>, komendy, zapytania, DTO) i pomocników HTTP
    /// (<c>Materials.Shared.Http</c>, <c>Materials.Shared.Auth</c>, typ wyniku z <c>Materials.Shared.Domain</c>, strona
    /// z <c>Materials.Shared.Paging</c>) — nie od
    /// domeny, infrastruktury, drugiego kontekstu, outboxa, trwałości ani EF Core.
    /// </summary>
    private static List<string> ApiViolations(string context)
        => Service.Violations(ns => IsIn(ns, context + ".Api"),
                ns => !(IsAllowedForApi(ns) || IsIn(ns, context + ".Api") || IsIn(ns, context + ".Application")))
            .ToList();

    /// <summary>Wspólne dla każdego API: BCL, ASP.NET Core, rozszerzenia hosta, MediatR i pomocnicy HTTP serwisu.</summary>
    private static bool IsAllowedForApi(string ns)
        => ns.Length == 0 || IsIn(ns, "System") || IsIn(ns, "Microsoft.AspNetCore") || IsIn(ns, "Microsoft.Extensions")
           || IsIn(ns, "Microsoft.Net.Http.Headers") || IsIn(ns, "MediatR")
           || IsIn(ns, "Materials.Shared.Http") || IsIn(ns, "Materials.Shared.Auth") || IsIn(ns, SharedDomain)
           || IsIn(ns, "Materials.Shared.Paging");

    private static void Check(string rule, IReadOnlyList<string> violations)
    {
        if (ReportDirectory is { } directory)
            File.WriteAllLines(Path.Combine(directory, rule + ".txt"), violations);

        violations.Should().BeEmpty();
    }
}
