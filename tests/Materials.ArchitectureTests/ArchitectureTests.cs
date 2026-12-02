using System.Reflection;
using Materials.Application;
using Materials.Contracts;
using Materials.Domain;
using Materials.Infrastructure;
using static Materials.ArchitectureTests.TypeDependencies;

namespace Materials.ArchitectureTests;

/// <summary>
/// Reguły zależności serwisu. Granice warstw (Domain, Contracts, Application, Infrastructure, Api, Worker) wyznaczają
/// projekty: reguły sprawdzają referencje zestawów i typy każdego zestawu. Granice obszarów wewnątrz warstw (Katalog,
/// Biblioteka, ContextMap, bloki wspólne) wyznaczają przestrzenie nazw (<see cref="AreaOf"/>).
/// Zmienna środowiskowa <c>MATERIALS_ARCH_REPORT</c> z katalogiem zapisuje tam listę naruszeń każdej reguły (<c>&lt;reguła&gt;.txt</c>).
/// </summary>
public class ArchitectureTests
{
    private const string DomainProject = "Materials.Domain";
    private const string ContractsProject = "Materials.Contracts";
    private const string ApplicationProject = "Materials.Application";
    private const string InfrastructureProject = "Materials.Infrastructure";
    private const string ApiProject = "Materials.Api";
    private const string WorkerProject = "Materials.Worker";

    private const string Markup = "Materials.Domain.Markup";

    /// <summary>Szkielety, których nie wolno używać w Markup.</summary>
    private static readonly string[] MarkupForbiddenFrameworks =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "MediatR", "Meilisearch"];

    /// <summary>Zestawy serwisu po nazwie projektu.</summary>
    private static readonly Dictionary<string, Assembly> Projects = new(StringComparer.Ordinal)
    {
        [DomainProject] = typeof(MaterialsDomain).Assembly,
        [ContractsProject] = typeof(ContentPublished).Assembly,
        [ApplicationProject] = typeof(MaterialsApplication).Assembly,
        [InfrastructureProject] = typeof(InfrastructureServiceCollectionExtensions).Assembly,
        [ApiProject] = typeof(Program).Assembly,
        // Program workera jest wewnętrzny (instrukcje najwyższego poziomu), więc zestaw po nazwie; referencja projektu kopiuje go obok testów.
        [WorkerProject] = Assembly.Load(new AssemblyName(WorkerProject)),
    };

    /// <summary>Kod serwisu z IL: projekty z kodem aplikacji (worker ma tylko własny <c>Program</c> i referencje zestawów).</summary>
    private static TypeDependencies Service
        => Of(Projects[DomainProject], Projects[ContractsProject], Projects[ApplicationProject], Projects[InfrastructureProject], Projects[ApiProject]);

    private static Type[] ServiceTypes
        => [.. new[] { DomainProject, ContractsProject, ApplicationProject, InfrastructureProject, ApiProject }.SelectMany(p => Projects[p].GetTypes())];

    public static string? ReportDirectory => Environment.GetEnvironmentVariable("MATERIALS_ARCH_REPORT");

    /// <summary>
    /// Graf projektów: Domain i Contracts bez projektów serwisu, Application → Domain, Contracts; Infrastructure →
    /// Application (i niżej); Api i Worker → Application, Infrastructure (i niżej). Zestaw może nie używać projektu, do
    /// którego ma referencję — reguła pilnuje, by nie sięgał do projektu spoza listy.
    /// </summary>
    [Theory]
    [InlineData(DomainProject)]
    [InlineData(ContractsProject)]
    [InlineData(ApplicationProject, DomainProject, ContractsProject)]
    [InlineData(InfrastructureProject, DomainProject, ContractsProject, ApplicationProject)]
    [InlineData(ApiProject, DomainProject, ContractsProject, ApplicationProject, InfrastructureProject)]
    [InlineData(WorkerProject, DomainProject, ContractsProject, ApplicationProject, InfrastructureProject)]
    public void Project_references_only_the_projects_below_it(string project, params string[] allowed)
        => Check(nameof(Project_references_only_the_projects_below_it) + "_" + project,
            [.. ReferencedAssemblies(project).Where(name => IsIn(name, "Materials") && !allowed.Contains(name))]);

    /// <summary>Domena zależy tylko od BCL i Markdig (parser, na którym stoi <c>Materials.Domain.Markup</c>).</summary>
    [Fact]
    public void Domain_references_only_the_BCL_and_Markdig()
        => Check(nameof(Domain_references_only_the_BCL_and_Markdig),
            [.. ReferencedAssemblies(DomainProject).Where(name => !(IsIn(name, "System") || name is "netstandard" or "mscorlib" or "Markdig"))]);

    /// <summary>
    /// Aplikacja nie zna EF Core, klienta SQL, hosta HTTP, MassTransit/RabbitMQ ani Meilisearch: zapisy przez repozytoria
    /// i jednostkę pracy, odczyty przez handlery zapytań w infrastrukturze i porty.
    /// </summary>
    [Fact]
    public void Application_references_no_persistence_host_messaging_or_search_framework()
        => Check(nameof(Application_references_no_persistence_host_messaging_or_search_framework),
            [.. ReferencedAssemblies(ApplicationProject).Where(name => IsPersistenceFramework(name) || IsIn(name, "Microsoft.AspNetCore")
                || IsMessagingFramework(name) || IsIn(name, "Meilisearch"))]);

    /// <summary>
    /// Typy domeny zależą tylko od BCL (<c>System.*</c>), domeny i Markdig. Pusta przestrzeń to typy pomocnicze kompilatora.
    /// </summary>
    [Fact]
    public void Domain_types_depend_only_on_BCL_Markdig_and_the_domain()
        => Check(nameof(Domain_types_depend_only_on_BCL_Markdig_and_the_domain),
            Service.TypeViolations(t => t.Assembly == DomainProject,
                d => !(d.Namespace.Length == 0 || IsIn(d.Namespace, "System") || IsIn(d.Namespace, "Markdig") || IsIn(d.Namespace, DomainProject))));

    [Fact]
    public void Catalog_and_Library_do_not_reference_each_other()
        => Check(nameof(Catalog_and_Library_do_not_reference_each_other),
            [.. Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.Catalog, d => AreaOf(d.Namespace, d.FullName) == Area.Library),
                .. Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.Library, d => AreaOf(d.Namespace, d.FullName) == Area.Catalog)]);

    [Fact]
    public void Markup_depends_on_no_framework_and_no_other_service_namespace()
        => Check(nameof(Markup_depends_on_no_framework_and_no_other_service_namespace),
            Service.Violations(ns => IsIn(ns, Markup),
                ns => MarkupForbiddenFrameworks.Any(f => IsIn(ns, f)) || (IsIn(ns, "Materials") && !IsIn(ns, Markup))));

    /// <summary>
    /// <c>ContextMap</c> (porty i zapytania „moje” w aplikacji, ich implementacje w infrastrukturze, kontroler „moje”) składa
    /// konteksty wyłącznie przez ich powierzchnię aplikacji (porty, zapytania, DTO): bez infrastruktury któregokolwiek kontekstu
    /// i bez EF Core / klienta SQL. Razem z <see cref="Catalog_and_Library_do_not_reference_each_other"/> znaczy to, że Biblioteka
    /// pyta Katalog tylko przez <c>ContextMap</c> i aplikację Katalogu.
    /// </summary>
    [Fact]
    public void ContextMap_depends_on_no_context_infrastructure()
        => Check(nameof(ContextMap_depends_on_no_context_infrastructure),
            Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.ContextMap,
                d => IsPersistenceFramework(d.Namespace)
                     || (IsIn(d.Namespace, InfrastructureProject) && AreaOf(d.Namespace, d.FullName) is Area.Catalog or Area.Library)));

    /// <summary>
    /// Strona zapisu katalogu: handlery komend (<c>*Handler</c>), ich pomocnicy i tłumacze zdarzeń nie znają EF Core,
    /// klienta SQL, infrastruktury ani API — dane tylko przez repozytoria, katalog odwołań i jednostkę pracy.
    /// </summary>
    [Fact]
    public void Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure()
        => Check(nameof(Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure),
            Service.TypeViolations(t => t.Assembly == ApplicationProject && AreaOf(t.Namespace, t.FullName) == Area.Catalog && IsWriteSide(t),
                d => IsPersistenceFramework(d.Namespace) || IsIn(d.Namespace, InfrastructureProject) || IsIn(d.Namespace, ApiProject)));

    /// <summary>
    /// Handlery komend na potoku: transakcję, zapis jednostki pracy i rozpoznawanie przegranej współbieżności ma
    /// wyłącznie <c>TransactionBehavior</c>. Handler zna repozytoria, usługi domenowe i zegar — nie zna jednostki pracy,
    /// transakcji, błędów trwałości ani typów dostępu do danych.
    /// </summary>
    [Fact]
    public void Pipeline_command_handlers_leave_transactions_saving_and_conflicts_to_the_pipeline()
    {
        var handlers = Service.Types.Where(t => t.Dependencies.Any(d => d.FullName.StartsWith(PipelineHandler, StringComparison.Ordinal))).ToList();

        handlers.Select(t => t.FullName).Should().Contain(
        [
            Workflow + "SubmitVersionForReviewHandler", Workflow + "ApproveVersionHandler",
            Workflow + "RejectVersionHandler", Workflow + "SendVersionBackToDraftHandler",
            Workflow + "PublishVersionHandler", Workflow + "WithdrawVersionHandler",
        ]);
        Check(nameof(Pipeline_command_handlers_leave_transactions_saving_and_conflicts_to_the_pipeline),
            handlers
                .Select(t => (t.FullName, Offending: t.Dependencies.Where(d => IsTransactionMechanics(d.FullName, d.Namespace)).Select(d => d.FullName).Distinct().Order(StringComparer.Ordinal).ToList()))
                .Where(t => t.Offending.Count > 0)
                .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
                .ToList());
    }

    private const string Workflow = "Materials.Application.Features.Workflow.";
    private const string PipelineHandler = "Materials.Application.BuildingBlocks.Pipeline.ICommandHandler";

    private static bool IsTransactionMechanics(string fullName, string ns)
        => fullName.StartsWith("Materials.Application.BuildingBlocks.IUnitOfWork", StringComparison.Ordinal)
           || fullName == "Materials.Application.BuildingBlocks.IPersistenceErrors"
           || fullName.EndsWith("UnitOfWork", StringComparison.Ordinal)
           || IsPersistenceFramework(ns) || IsIn(ns, "System.Transactions") || IsIn(ns, "System.Data");

    /// <summary>Komendy potoku są obsługiwane przez handlery potoku (a nie zwykłe handlery MediatR z własną transakcją).</summary>
    [Fact]
    public void Every_pipeline_command_has_a_pipeline_handler()
    {
        var types = ServiceTypes;
        var commands = types.Where(t => t is { IsClass: true, IsAbstract: false } && typeof(Materials.Application.BuildingBlocks.Pipeline.ICommand).IsAssignableFrom(t)).ToList();
        var handled = types
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Materials.Application.BuildingBlocks.Pipeline.ICommandHandler<,>))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        commands.Should().NotBeEmpty();
        Check(nameof(Every_pipeline_command_has_a_pipeline_handler), [.. commands.Where(c => !handled.Contains(c)).Select(c => c.FullName!)]);
    }

    /// <summary>
    /// Porty domeny (interfejsy w <c>Materials.Domain</c>: repozytoria, katalog odwołań) implementuje wyłącznie infrastruktura
    /// własnego obszaru; same porty i usługi domenowe, które z nich korzystają, podlegają regule czystości domeny.
    /// </summary>
    [Theory]
    [InlineData(Area.Catalog)]
    [InlineData(Area.Library)]
    public void Domain_ports_are_implemented_only_by_the_infrastructure_of_their_area(Area area)
    {
        var types = ServiceTypes;
        var ports = types.Where(t => t.IsInterface && t.Assembly == Projects[DomainProject] && AreaOf(t) == area).ToHashSet();

        ports.Should().NotBeEmpty();
        Check(nameof(Domain_ports_are_implemented_only_by_the_infrastructure_of_their_area) + "_" + area,
            [.. types
                .Where(t => t is { IsClass: true, Namespace: not null })
                .Where(t => !(AreaOf(t) == area && (t.Assembly == Projects[DomainProject] || t.Assembly == Projects[InfrastructureProject])))
                .Where(t => t.GetInterfaces().Any(i => ports.Contains(i.IsGenericType ? i.GetGenericTypeDefinition() : i)))
                .Select(t => t.FullName!)]);
    }

    /// <summary>Potok komend i pozostałe wspólne abstrakcje aplikacji nie znają EF Core, klienta SQL ani hosta HTTP.</summary>
    [Fact]
    public void Shared_application_depends_on_no_persistence_framework_and_no_host()
        => Check(nameof(Shared_application_depends_on_no_persistence_framework_and_no_host),
            Service.TypeViolations(t => t.Assembly == ApplicationProject && AreaOf(t.Namespace, t.FullName) == Area.Shared,
                d => IsPersistenceFramework(d.Namespace) || IsIn(d.Namespace, "Microsoft.AspNetCore")));

    private static readonly string[] WriteSideHelpers =
        ["DraftSave", "DraftFailures", "ReferenceChecks", "DictionaryChecks", "VersionCommandValidator", "CourseCommandValidator", "TransitionTarget", "ICatalogUnitOfWork"];

    private static bool IsWriteSide(TypeDependencies.TypeInfo type)
    {
        var name = type.FullName[(type.FullName.LastIndexOf('.') + 1)..].Split('`')[0];
        return name.EndsWith("Handler", StringComparison.Ordinal) || WriteSideHelpers.Contains(name)
            || IsIn(type.Namespace, "Materials.Application.IntegrationEvents");
    }

    private static bool IsPersistenceFramework(string name)
        => IsIn(name, "Microsoft.EntityFrameworkCore") || IsIn(name, "Microsoft.Data.SqlClient");

    /// <summary>Bloki wspólne serwisu nie znają żadnego obszaru; to, co należy do obszaru, żyje w nim albo w <c>ContextMap</c>.</summary>
    [Fact]
    public void Shared_depends_on_no_area()
        => Check(nameof(Shared_depends_on_no_area),
            Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.Shared,
                d => AreaOf(d.Namespace, d.FullName) is Area.Catalog or Area.Library or Area.ContextMap));

    /// <summary>
    /// MassTransit i klient RabbitMQ tylko w infrastrukturze komunikatów (<c>Materials.Infrastructure.Messaging</c>) i w klasach
    /// konsumentów (<c>*Consumer</c> w <c>Materials.Infrastructure.Messaging.*</c>); reszta serwisu zna port
    /// <c>IEventTransport</c> i komendy.
    /// </summary>
    [Fact]
    public void MassTransit_is_used_only_by_the_messaging_infrastructure_and_consumer_classes()
        => Check(nameof(MassTransit_is_used_only_by_the_messaging_infrastructure_and_consumer_classes),
            Service.TypeViolations(t => t.Namespace != Messaging && !IsConsumer(t), d => IsMessagingFramework(d.Namespace)));

    /// <summary>Domena i aplikacja nie wiedzą o magistrali: ani MassTransit/RabbitMQ, ani infrastruktury komunikatów.</summary>
    [Fact]
    public void Domain_and_application_know_nothing_of_messaging()
        => Check(nameof(Domain_and_application_know_nothing_of_messaging),
            Service.TypeViolations(t => t.Assembly is DomainProject or ApplicationProject,
                d => IsMessagingFramework(d.Namespace) || IsIn(d.Namespace, Messaging)));

    /// <summary>
    /// Zaliczenie quizu przychodzi wyłącznie z magistrali: komenda systemowa <c>RecordQuizCompletion</c> (użytkownik z treści
    /// wiadomości, bez tokenu) nie jest osiągalna z API HTTP.
    /// </summary>
    [Fact]
    public void System_initiated_commands_are_not_reachable_from_http()
        => Check(nameof(System_initiated_commands_are_not_reachable_from_http),
            Service.TypeViolations(t => t.Assembly == ApiProject,
                d => d.FullName == typeof(Materials.Application.Library.Features.Completion.RecordQuizCompletion).FullName));

    private const string Messaging = "Materials.Infrastructure.Messaging";

    private static bool IsMessagingFramework(string name) => IsIn(name, "MassTransit") || IsIn(name, "RabbitMQ");

    private static bool IsConsumer(TypeDependencies.TypeInfo type)
        => type.FullName.EndsWith("Consumer", StringComparison.Ordinal) && IsIn(type.Namespace, Messaging);

    /// <summary>
    /// Kontrolery obszaru zależą tylko od aplikacji własnego obszaru (<c>ISender</c>, komendy, zapytania, DTO) i pomocników HTTP
    /// (<c>Materials.Api.Http</c>, <c>Materials.Api.Auth</c>, typ wyniku z <c>Materials.Domain.BuildingBlocks</c>, strona
    /// z <c>Materials.Application.Paging</c>) — nie od domeny, infrastruktury, drugiego obszaru, outboxa, trwałości ani EF Core.
    /// </summary>
    [Theory]
    [InlineData(Area.Catalog)]
    [InlineData(Area.Library)]
    public void Api_of_an_area_depends_only_on_its_application(Area area)
        => Check(nameof(Api_of_an_area_depends_only_on_its_application) + "_" + area,
            Service.TypeViolations(t => t.Assembly == ApiProject && AreaOf(t.Namespace, t.FullName) == area,
                d => !(IsAllowedForApi(d.Namespace)
                       || (AreaOf(d.Namespace, d.FullName) == area && (IsIn(d.Namespace, ApiProject) || IsIn(d.Namespace, ApplicationProject))))));

    /// <summary>
    /// Kontroler <c>ContextMap</c> (odczyty „moje”) składa oba obszary tylko przez ich aplikację i filtr kontekstu czytelnika
    /// z API Katalogu — bez domeny i infrastruktury obszarów.
    /// </summary>
    [Fact]
    public void ContextMap_api_depends_only_on_application_and_http_helpers()
        => Check(nameof(ContextMap_api_depends_only_on_application_and_http_helpers),
            Service.TypeViolations(t => t.Assembly == ApiProject && AreaOf(t.Namespace, t.FullName) == Area.ContextMap,
                d => !(IsAllowedForApi(d.Namespace)
                       || (IsIn(d.Namespace, ApplicationProject) && AreaOf(d.Namespace, d.FullName) is not Area.Shared)
                       || (IsIn(d.Namespace, ApiProject) && AreaOf(d.Namespace, d.FullName) is Area.Catalog or Area.ContextMap))));

    /// <summary>Wspólne dla każdego kontrolera: BCL, ASP.NET Core, rozszerzenia hosta, MediatR i pomocnicy HTTP serwisu.</summary>
    private static bool IsAllowedForApi(string ns)
        => ns.Length == 0 || IsIn(ns, "System") || IsIn(ns, "Microsoft.AspNetCore") || IsIn(ns, "Microsoft.Extensions")
           || IsIn(ns, "Microsoft.Net.Http.Headers") || IsIn(ns, "MediatR")
           || IsIn(ns, "Materials.Api.Http") || IsIn(ns, "Materials.Api.Auth") || IsIn(ns, "Materials.Domain.BuildingBlocks")
           || IsIn(ns, "Materials.Application.Paging");

    /// <summary>Obszar typu serwisu: przestrzeń nazw w warstwie wyznacza obszar, typy składające warstwę są poza obszarami.</summary>
    public enum Area
    {
        /// <summary>Spoza serwisu (BCL, biblioteki) albo kontrakty.</summary>
        Outside,

        /// <summary>Punkty składania warstwy (rejestracje DI, znaczniki zestawów).</summary>
        Composition,

        /// <summary>Bloki wspólne: <c>Domain.BuildingBlocks</c>, <c>Application.BuildingBlocks</c>, <c>Application.Paging</c>, trwałość, outbox i komunikaty bez obszaru, pomocnicy HTTP.</summary>
        Shared,

        /// <summary>Składanie obszarów: odczyty „moje” i fakty katalogu dla Biblioteki.</summary>
        ContextMap,

        /// <summary>Katalog (redakcja, odczyty czytelnika, wyszukiwanie) — wszystko, co nie należy do innego obszaru.</summary>
        Catalog,

        /// <summary>Biblioteka użytkownika (aktywność: zdarzenia klienta, postęp, ulubione, zapisy na kursy).</summary>
        Library,
    }

    private static readonly string[] CompositionTypes =
    [
        "Materials.Domain.MaterialsDomain", "Materials.Application.MaterialsApplication",
        "Materials.Application.ApplicationServiceCollectionExtensions", "Materials.Infrastructure.InfrastructureServiceCollectionExtensions",
    ];

    private static readonly string[] SharedNamespaces =
    [
        "Materials.Domain.BuildingBlocks", "Materials.Application.BuildingBlocks", "Materials.Application.Paging",
        "Materials.Infrastructure.Outbox", "Materials.Api.Http", "Materials.Api.Auth", "Materials.Api.Health",
    ];

    /// <summary>Przestrzenie bez podprzestrzeni: ich podprzestrzenie <c>.Catalog</c> / <c>.Library</c> należą do obszarów.</summary>
    private static readonly string[] SharedRootNamespaces = ["Materials.Infrastructure.Persistence", Messaging];

    private static readonly string[] ContextMapNamespaces = ["Materials.Application.ContextMap", "Materials.Infrastructure.ContextMap"];

    private const string ContextMapController = "Materials.Api.Controllers.MeLibraryController";

    private static readonly string[] LibraryNamespaces =
    [
        "Materials.Domain.Library", "Materials.Application.Library", "Materials.Infrastructure.Persistence.Library",
        "Materials.Infrastructure.Features.Library", "Materials.Infrastructure.Messaging.Library", "Materials.Api.Controllers.ClientEvents",
    ];

    private const string LibraryModule = "Materials.Infrastructure.ActivityModule";

    private static Area AreaOf(Type type)
    {
        while (type.DeclaringType is { } parent)
            type = parent;
        return AreaOf(type.Namespace ?? "", type.FullName!);
    }

    private static Area AreaOf(string ns, string fullName)
    {
        if (!IsIn(ns, "Materials") || IsIn(ns, ContractsProject)) return Area.Outside;
        if (CompositionTypes.Contains(fullName)) return Area.Composition;
        if (fullName == ContextMapController || ContextMapNamespaces.Any(root => IsIn(ns, root))) return Area.ContextMap;
        if (fullName == LibraryModule || LibraryNamespaces.Any(root => IsIn(ns, root))) return Area.Library;
        if (SharedRootNamespaces.Contains(ns) || SharedNamespaces.Any(root => IsIn(ns, root))) return Area.Shared;
        return Area.Catalog;
    }

    private static IEnumerable<string> ReferencedAssemblies(string project)
        => Projects[project].GetReferencedAssemblies().Select(a => a.Name!);

    private static void Check(string rule, IReadOnlyList<string> violations)
    {
        if (ReportDirectory is { } directory)
            File.WriteAllLines(Path.Combine(directory, rule + ".txt"), violations);

        violations.Should().BeEmpty();
    }
}
