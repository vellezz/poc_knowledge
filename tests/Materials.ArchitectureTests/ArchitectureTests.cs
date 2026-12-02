extern alias worker;
using System.Reflection;
using Materials.Application;
using Materials.Contracts;
using Materials.Domain;
using Materials.Infrastructure;
using static Materials.ArchitectureTests.TypeDependencies;

namespace Materials.ArchitectureTests;

/// <summary>
/// Reguły zależności serwisu. Granice warstw (Domain, Contracts, Application, Infrastructure, Api, Worker) wyznaczają
/// projekty: reguły sprawdzają referencje zestawów i typy każdego zestawu. Obszary wewnątrz warstw (Katalog, Biblioteka,
/// trwałość, bloki wspólne) wyznaczają przestrzenie nazw (<see cref="AreaOf"/>).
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

    /// <summary>Parser treści na Markdig: implementacja portu <c>IMarkupProcessor</c> domeny.</summary>
    private const string MarkupParser = "Materials.Infrastructure.Markup";

    /// <summary>Magazyn plików na S3: jedyne miejsce z typami <c>Amazon.*</c>.</summary>
    private const string StorageNamespace = "Materials.Infrastructure.Storage";

    /// <summary>Szkielety, których nie wolno używać w Markup.</summary>
    private static readonly string[] MarkupForbiddenFrameworks =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "MediatR", "Meilisearch"];

    /// <summary>Zestawy serwisu po nazwie projektu.</summary>
    private static readonly Dictionary<string, Assembly> Projects = new(StringComparer.Ordinal)
    {
        [DomainProject] = typeof(MaterialsDomain).Assembly,
        [ContractsProject] = typeof(ContentPublished).Assembly,
        [ApplicationProject] = typeof(MaterialsApplication).Assembly,
        [InfrastructureProject] = typeof(DependencyInjection).Assembly,
        [ApiProject] = typeof(Program).Assembly,
        [WorkerProject] = typeof(worker::Program).Assembly,
    };

    /// <summary>Kod serwisu z IL: wszystkie projekty serwisu.</summary>
    private static TypeDependencies Service
        => Of(Projects[DomainProject], Projects[ContractsProject], Projects[ApplicationProject], Projects[InfrastructureProject], Projects[ApiProject],
            Projects[WorkerProject]);

    private static Type[] ServiceTypes
        => [.. new[] { DomainProject, ContractsProject, ApplicationProject, InfrastructureProject, ApiProject, WorkerProject }.SelectMany(p => Projects[p].GetTypes())];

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

    /// <summary>
    /// Worker: konsumenci znają kontrakty, przypadki użycia (komendy aplikacji) i typ wyniku (<c>Materials.Domain.BuildingBlocks</c>
    /// — zestaw domeny jest w referencjach tylko przez niego); infrastrukturę zna wyłącznie <c>Program</c> (składanie). Api nie zna.
    /// </summary>
    [Fact]
    public void Worker_knows_contracts_application_and_results_and_only_its_program_composes_infrastructure()
        => Check(nameof(Worker_knows_contracts_application_and_results_and_only_its_program_composes_infrastructure),
            [.. Service.TypeViolations(t => t.Assembly == WorkerProject && !IsWorkerProgram(t.FullName),
                    d => IsIn(d.Namespace, "Materials") && !IsAllowedForWorker(d.Namespace)),
                .. Service.TypeViolations(t => t.Assembly == WorkerProject && IsWorkerProgram(t.FullName),
                    d => IsIn(d.Namespace, "Materials") && !(IsAllowedForWorker(d.Namespace) || IsIn(d.Namespace, InfrastructureProject)))]);

    private static bool IsWorkerProgram(string fullName) => fullName.StartsWith("Program", StringComparison.Ordinal);

    private static bool IsAllowedForWorker(string ns)
        => IsIn(ns, WorkerProject) || IsIn(ns, ContractsProject) || IsIn(ns, ApplicationProject) || IsIn(ns, "Materials.Domain.BuildingBlocks") || IsIn(ns, DomainCodes);

    /// <summary>Infrastruktura bez ASP.NET Core: tylko pakiety rozszerzeń hosta <c>Microsoft.Extensions.*</c> (hosty dokładają HTTP).</summary>
    [Fact]
    public void Infrastructure_references_no_AspNetCore()
        => Check(nameof(Infrastructure_references_no_AspNetCore),
            [.. ReferencedAssemblies(InfrastructureProject).Where(name => IsIn(name, "Microsoft.AspNetCore")),
                .. Service.TypeViolations(t => t.Assembly == InfrastructureProject, d => IsIn(d.Namespace, "Microsoft.AspNetCore"))]);

    /// <summary>Klient S3 (<c>Amazon.*</c>) tylko w <c>Materials.Infrastructure.Storage</c>, za portem <c>IMediaStorage</c>.</summary>
    [Fact]
    public void Amazon_types_are_used_only_in_infrastructure_storage()
        => Check(nameof(Amazon_types_are_used_only_in_infrastructure_storage),
            Service.TypeViolations(t => !IsIn(t.Namespace, StorageNamespace), d => IsIn(d.Namespace, "Amazon")));

    /// <summary>Domena zależy tylko od BCL; parser treści (Markdig) stoi za portem <c>IMarkupProcessor</c> w infrastrukturze.</summary>
    [Fact]
    public void Domain_references_only_the_BCL()
        => Check(nameof(Domain_references_only_the_BCL),
            [.. ReferencedAssemblies(DomainProject).Where(name => !(IsIn(name, "System") || name is "netstandard" or "mscorlib"))]);

    /// <summary>
    /// Aplikacja nie zna EF Core, klienta SQL, hosta HTTP, MassTransit/RabbitMQ ani Meilisearch: zapisy przez repozytoria
    /// i jednostkę pracy, odczyty przez handlery zapytań w infrastrukturze i porty.
    /// </summary>
    [Fact]
    public void Application_references_no_persistence_host_messaging_or_search_framework()
        => Check(nameof(Application_references_no_persistence_host_messaging_or_search_framework),
            [.. ReferencedAssemblies(ApplicationProject).Where(name => IsPersistenceFramework(name) || IsIn(name, "Microsoft.AspNetCore")
                || IsMessagingFramework(name) || IsIn(name, "Meilisearch") || IsIn(name, "AWSSDK"))]);

    /// <summary>
    /// Typy domeny zależą tylko od BCL (<c>System.*</c>) i domeny. Pusta przestrzeń to typy pomocnicze kompilatora.
    /// </summary>
    [Fact]
    public void Domain_types_depend_only_on_BCL_and_the_domain()
        => Check(nameof(Domain_types_depend_only_on_BCL_and_the_domain),
            Service.TypeViolations(t => t.Assembly == DomainProject,
                d => !(d.Namespace.Length == 0 || IsIn(d.Namespace, "System") || IsIn(d.Namespace, DomainProject))));

    /// <summary>
    /// Domena i przypadki użycia zmieniające dane: Katalog i Biblioteka nie znają nawzajem swoich typów (agregaty odwołują
    /// się do siebie tylko identyfikatorem, biblioteka pyta o fakty katalogu przez port <c>ICatalogFacts</c>). Odczyty
    /// „moje” (<see cref="LibraryReadFeatures"/>) pokazują streszczenia materiałów obok stanu biblioteki, więc znają typy
    /// odczytu czytelnika; składają je zapytania na jednym modelu odczytu w infrastrukturze.
    /// </summary>
    [Fact]
    public void Catalog_and_Library_domain_and_application_do_not_reference_each_other()
        => Check(nameof(Catalog_and_Library_domain_and_application_do_not_reference_each_other),
            [.. Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace, t.FullName) == Area.Catalog, d => AreaOf(d.Namespace, d.FullName) == Area.Library),
                .. Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace, t.FullName) == Area.Library, d => AreaOf(d.Namespace, d.FullName) == Area.Catalog)]);

    private static readonly string[] LibraryReadFeatures =
        ["Materials.Application.Features.Library.MyLibrary", "Materials.Application.Features.Library.MyCourses"];

    /// <summary>
    /// Tłumacze zdarzeń obu obszarów leżą, jak we wzorcu, w jednym folderze <c>Application/IntegrationEvents</c>; każdy zna
    /// tylko swoje zdarzenie domenowe i swój kontrakt, więc ich obszar wyznacza zdarzenie, nie przestrzeń nazw.
    /// </summary>
    private const string IntegrationEvents = "Materials.Application.IntegrationEvents";

    private static bool IsAreaIsolated(TypeDependencies.TypeInfo type)
        => type.Assembly == DomainProject
           || (type.Assembly == ApplicationProject && !LibraryReadFeatures.Any(root => IsIn(type.Namespace, root))
               && !IsIn(type.Namespace, IntegrationEvents));

    [Fact]
    public void Markup_depends_on_no_framework_and_no_other_service_namespace()
        => Check(nameof(Markup_depends_on_no_framework_and_no_other_service_namespace),
            Service.Violations(ns => IsIn(ns, Markup) || IsIn(ns, MarkupParser),
                ns => MarkupForbiddenFrameworks.Any(f => IsIn(ns, f)) || (IsIn(ns, "Materials") && !IsIn(ns, Markup) && !IsIn(ns, MarkupParser))));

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
            Versions + "SubmitVersionForReview.SubmitVersionForReviewHandler", Versions + "ApproveVersion.ApproveVersionHandler",
            Versions + "RejectVersion.RejectVersionHandler", Versions + "SendVersionBackToDraft.SendVersionBackToDraftHandler",
            Versions + "PublishVersion.PublishVersionHandler", Versions + "WithdrawVersion.WithdrawVersionHandler",
            Versions + "SaveVersion.SaveVersionHandler", Versions + "CreateVersion.CreateVersionHandler",
            "Materials.Application.Features.CourseVersions.TransitionCourseVersion.TransitionCourseVersionHandler",
            "Materials.Application.Features.Contents.DeleteContent.DeleteContentHandler",
            "Materials.Application.Features.Tags.UpsertTag.UpsertTagHandler",
        ]);
        Check(nameof(Pipeline_command_handlers_leave_transactions_saving_and_conflicts_to_the_pipeline),
            handlers
                .Select(t => (t.FullName, Offending: t.Dependencies.Where(d => IsTransactionMechanics(d.FullName, d.Namespace)).Select(d => d.FullName).Distinct().Order(StringComparer.Ordinal).ToList()))
                .Where(t => t.Offending.Count > 0)
                .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
                .ToList());
    }

    private const string Versions = "Materials.Application.Features.ContentVersions.";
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
        var commands = types.Where(t => t is { IsClass: true, IsAbstract: false }
            && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Materials.Application.BuildingBlocks.Pipeline.ICommand<>))).ToList();
        var handled = types
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Materials.Application.BuildingBlocks.Pipeline.ICommandHandler<,>))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        commands.Should().NotBeEmpty();
        Check(nameof(Every_pipeline_command_has_a_pipeline_handler), [.. commands.Where(c => !handled.Contains(c)).Select(c => c.FullName!)]);
    }

    /// <summary>
    /// Porty domeny (interfejsy w <c>Materials.Domain</c>: repozytoria, katalog odwołań) implementuje wyłącznie trwałość
    /// serwisu (repozytoria modelu zapisu) albo domena własnego obszaru; same porty i usługi domenowe, które z nich
    /// korzystają, podlegają regule czystości domeny.
    /// </summary>
    [Theory]
    [InlineData(Area.Catalog)]
    [InlineData(Area.Library)]
    public void Domain_ports_are_implemented_only_by_the_persistence(Area area)
    {
        var types = ServiceTypes;
        var ports = types.Where(t => t.IsInterface && t.Assembly == Projects[DomainProject] && AreaOf(t) == area).ToHashSet();

        ports.Should().NotBeEmpty();
        Check(nameof(Domain_ports_are_implemented_only_by_the_persistence) + "_" + area,
            [.. types
                .Where(t => t is { IsClass: true, Namespace: not null })
                .Where(t => !((AreaOf(t) == area && t.Assembly == Projects[DomainProject])
                              || (AreaOf(t) == Area.Persistence && t.Assembly == Projects[InfrastructureProject])
                              || IsIn(t.Namespace!, MarkupParser)))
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
        ["ReferenceChecks", "CourseReferenceChecks", "DictionaryChecks", "ContentRevisionMapping", "CourseRevisionMapping", "CurrentEditor", "FieldRules", "ListRules"];

    private static bool IsWriteSide(TypeDependencies.TypeInfo type)
    {
        var name = type.FullName[(type.FullName.LastIndexOf('.') + 1)..].Split('`')[0];
        return name.EndsWith("Handler", StringComparison.Ordinal) || name.EndsWith("Validator", StringComparison.Ordinal) || WriteSideHelpers.Contains(name)
            || IsIn(type.Namespace, "Materials.Application.IntegrationEvents");
    }

    private static bool IsPersistenceFramework(string name)
        => IsIn(name, "Microsoft.EntityFrameworkCore") || IsIn(name, "Microsoft.Data.SqlClient");

    /// <summary>Bloki wspólne serwisu nie znają żadnego obszaru; to, co należy do obszaru, żyje w nim.</summary>
    [Fact]
    public void Shared_depends_on_no_area()
        => Check(nameof(Shared_depends_on_no_area),
            Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.Shared,
                d => AreaOf(d.Namespace, d.FullName) is Area.Catalog or Area.Library or Area.Persistence));

    /// <summary>
    /// Model odczytu to płaskie wiersze: żaden wiersz (<c>Persistence.Read.Models</c>) nie ma właściwości typu wiersza ani
    /// kolekcji wierszy. Zapytania łączą tabele jawnie (<c>join</c>) po kluczach obcych.
    /// </summary>
    [Fact]
    public void Read_model_rows_have_no_navigations()
        => Check(nameof(Read_model_rows_have_no_navigations),
            [.. Projects[InfrastructureProject].GetTypes()
                .Where(t => t.Namespace == ReadModels)
                .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(p => IsReadRow(p.PropertyType)
                                || p.PropertyType.GetGenericArguments().Any(IsReadRow)
                                || (p.PropertyType.GetElementType() is { } element && IsReadRow(element)))
                    .Select(p => $"{t.FullName}.{p.Name}: {p.PropertyType}"))]);

    private const string ReadModels = "Materials.Infrastructure.Persistence.Read.Models";

    private static bool IsReadRow(Type type) => type.Namespace == ReadModels && type.Name.EndsWith("Row", StringComparison.Ordinal);

    /// <summary>
    /// MassTransit i klient RabbitMQ tylko w infrastrukturze komunikatów (<c>Materials.Infrastructure.Messaging</c>), w kontekście
    /// zapisu (encje outboxa i inboxa w modelu, stan inboxa przy porzucaniu zmian), w Workerze (konsumenci) i w składaniu
    /// (<c>AddInfrastructure</c> przyjmuje rejestrację konsumentów, <c>Program</c> hostów ją podaje); reszta serwisu zna port
    /// <c>IIntegrationEventPublisher</c> i komendy.
    /// </summary>
    [Fact]
    public void MassTransit_is_used_only_by_the_messaging_infrastructure_the_write_context_the_worker_and_composition()
        => Check(nameof(MassTransit_is_used_only_by_the_messaging_infrastructure_the_write_context_the_worker_and_composition),
            Service.TypeViolations(t => t.Namespace != Messaging && t.Assembly != WorkerProject && !t.FullName.StartsWith(WriteContext, StringComparison.Ordinal)
                                        && !CompositionTypes.Contains(t.FullName) && !t.FullName.StartsWith("Program", StringComparison.Ordinal),
                d => IsMessagingFramework(d.Namespace)));

    private const string WriteContext = "Materials.Infrastructure.Persistence.Write.MaterialsWriteDbContext";

    /// <summary>Domena i aplikacja nie wiedzą o magistrali: ani MassTransit/RabbitMQ, ani infrastruktury komunikatów.</summary>
    [Fact]
    public void Domain_and_application_know_nothing_of_messaging()
        => Check(nameof(Domain_and_application_know_nothing_of_messaging),
            Service.TypeViolations(t => t.Assembly is DomainProject or ApplicationProject,
                d => IsMessagingFramework(d.Namespace) || IsIn(d.Namespace, Messaging)));

    /// <summary>
    /// Komendy systemowe przychodzą wyłącznie z magistrali (Worker): <c>RecordQuizCompletion</c> (użytkownik z treści
    /// wiadomości, bez tokenu) i <c>RefreshSearchDocument</c> (własne zdarzenia) nie są osiągalne z API HTTP.
    /// </summary>
    [Fact]
    public void System_initiated_commands_are_not_reachable_from_http()
        => Check(nameof(System_initiated_commands_are_not_reachable_from_http),
            Service.TypeViolations(t => t.Assembly == ApiProject,
                d => d.FullName == typeof(Materials.Application.Features.Library.Quizzes.RecordQuizCompletion.RecordQuizCompletion).FullName
                     || d.FullName == typeof(Materials.Application.Features.Search.RefreshSearchDocument.RefreshSearchDocument).FullName));

    private const string Messaging = "Materials.Infrastructure.Messaging";

    private static bool IsMessagingFramework(string name) => IsIn(name, "MassTransit") || IsIn(name, "RabbitMQ");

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
            Service.TypeViolations(t => t.Assembly == ApiProject && t.FullName != MyLibraryController && AreaOf(t.Namespace, t.FullName) == area,
                d => !(IsAllowedForApi(d.Namespace)
                       || (AreaOf(d.Namespace, d.FullName) == area && (IsIn(d.Namespace, ApiProject) || IsIn(d.Namespace, ApplicationProject))))));

    /// <summary>
    /// Kontroler odczytów „moje” pokazuje stan biblioteki obok streszczeń materiałów: zależy od aplikacji obu obszarów
    /// i filtra kontekstu czytelnika z API katalogu — bez domeny, infrastruktury i trwałości.
    /// </summary>
    [Fact]
    public void My_library_controller_depends_only_on_application_and_http_helpers()
        => Check(nameof(My_library_controller_depends_only_on_application_and_http_helpers),
            Service.TypeViolations(t => t.FullName == MyLibraryController,
                d => !(IsAllowedForApi(d.Namespace)
                       || (IsIn(d.Namespace, ApplicationProject) && AreaOf(d.Namespace, d.FullName) is not Area.Shared)
                       || (IsIn(d.Namespace, ApiProject) && AreaOf(d.Namespace, d.FullName) is Area.Catalog))));

    private const string MyLibraryController = "Materials.Api.Controllers.MeLibraryController";

    /// <summary>Wspólne dla każdego kontrolera: BCL, ASP.NET Core, rozszerzenia hosta, MediatR i pomocnicy HTTP serwisu.</summary>
    private static bool IsAllowedForApi(string ns)
        => ns.Length == 0 || IsIn(ns, "System") || IsIn(ns, "Microsoft.AspNetCore") || IsIn(ns, "Microsoft.Extensions")
           || IsIn(ns, "Microsoft.Net.Http.Headers") || IsIn(ns, "MediatR")
           || IsIn(ns, "Materials.Api.Http") || IsIn(ns, "Materials.Api.Auth") || IsIn(ns, "Materials.Domain.BuildingBlocks") || IsIn(ns, DomainCodes)
           || IsIn(ns, "Materials.Application.Paging");

    /// <summary>Obszar typu serwisu: przestrzeń nazw w warstwie wyznacza obszar, typy składające warstwę są poza obszarami.</summary>
    public enum Area
    {
        /// <summary>Spoza serwisu (BCL, biblioteki) albo kontrakty.</summary>
        Outside,

        /// <summary>Punkty składania warstwy (rejestracje DI, znaczniki zestawów).</summary>
        Composition,

        /// <summary>Bloki wspólne: <c>Domain.BuildingBlocks</c>, <c>Application.BuildingBlocks</c>, <c>Application.Paging</c>, outbox i komunikaty bez obszaru, pomocnicy HTTP.</summary>
        Shared,

        /// <summary>Trwałość serwisu: jeden model zapisu (agregaty obu obszarów, repozytoria, migracje) i jeden model odczytu.</summary>
        Persistence,

        /// <summary>Katalog (redakcja, odczyty czytelnika, wyszukiwanie) — wszystko, co nie należy do innego obszaru.</summary>
        Catalog,

        /// <summary>Biblioteka użytkownika (aktywność: zdarzenia klienta, postęp, ulubione, zapisy na kursy).</summary>
        Library,
    }

    private static readonly string[] CompositionTypes =
    [
        "Materials.Domain.MaterialsDomain", "Materials.Application.MaterialsApplication",
        "Materials.Application.ApplicationServiceCollectionExtensions", "Materials.Infrastructure.DependencyInjection",
        "Materials.Infrastructure.HealthTags", "Materials.Infrastructure.BuildTimeDocumentGeneration",
        "Materials.Infrastructure.Messaging.MessagingModule",
    ];

    /// <summary>Typy wspólne obu obszarów poza blokami wspólnymi: zakresy tokenu serwisu (<c>[RequiresScope]</c> komend obu obszarów).</summary>
    private static readonly string[] SharedTypes = ["Materials.Application.MaterialsScopes"];

    /// <summary>
    /// Experience, language and dictionary codes: value objects both areas carry from the API edge to the database, so
    /// they belong to neither area.
    /// </summary>
    private const string DomainCodes = "Materials.Domain.Codes";

    private static readonly string[] SharedNamespaces =
    [
        "Materials.Domain.BuildingBlocks", DomainCodes, "Materials.Application.BuildingBlocks", "Materials.Application.Paging",
        "Materials.Api.Http", "Materials.Api.Auth", "Materials.Api.Health",
    ];

    /// <summary>
    /// Przestrzenie bez podprzestrzeni (techniczne klocki trwałości i komunikatów): podprzestrzenie trwałości to
    /// <see cref="Area.Persistence"/>, a <c>.Library</c> komunikatów — Biblioteka.
    /// </summary>
    private static readonly string[] SharedRootNamespaces = [PersistenceNamespace, Messaging];

    private const string PersistenceNamespace = "Materials.Infrastructure.Persistence";

    private static readonly string[] LibraryNamespaces =
    [
        "Materials.Domain.Library", "Materials.Application.Features.Library",
        "Materials.Infrastructure.Features.Library", "Materials.Api.Controllers.ClientEvents",
    ];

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
        if (SharedTypes.Contains(fullName) || SharedRootNamespaces.Contains(ns) || SharedNamespaces.Any(root => IsIn(ns, root))) return Area.Shared;
        if (IsIn(ns, PersistenceNamespace)) return Area.Persistence;
        if (LibraryNamespaces.Any(root => IsIn(ns, root))) return Area.Library;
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
