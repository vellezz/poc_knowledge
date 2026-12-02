extern alias worker;
using System.Reflection;
using Materials.Application;
using Materials.Contracts;
using Materials.Domain;
using Materials.Infrastructure;
using static Materials.ArchitectureTests.TypeDependencies;

namespace Materials.ArchitectureTests;

public class ArchitectureTests
{
    private const string DomainProject = "Materials.Domain";
    private const string ContractsProject = "Materials.Contracts";
    private const string ApplicationProject = "Materials.Application";
    private const string InfrastructureProject = "Materials.Infrastructure";
    private const string ApiProject = "Materials.Api";
    private const string WorkerProject = "Materials.Worker";

    private const string Markup = "Materials.Domain.Markup";

    private const string MarkupParser = "Materials.Infrastructure.Markup";

    private const string StorageNamespace = "Materials.Infrastructure.Storage";

    private static readonly string[] MarkupForbiddenFrameworks =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "MediatR", "Meilisearch"];

    private static readonly Dictionary<string, Assembly> Projects = new(StringComparer.Ordinal)
    {
        [DomainProject] = typeof(MaterialsDomain).Assembly,
        [ContractsProject] = typeof(ContentPublished).Assembly,
        [ApplicationProject] = typeof(MaterialsApplication).Assembly,
        [InfrastructureProject] = typeof(DependencyInjection).Assembly,
        [ApiProject] = typeof(Program).Assembly,
        [WorkerProject] = typeof(worker::Program).Assembly,
    };

    private static TypeDependencies Service
        => Of(Projects[DomainProject], Projects[ContractsProject], Projects[ApplicationProject], Projects[InfrastructureProject], Projects[ApiProject],
            Projects[WorkerProject]);

    private static Type[] ServiceTypes
        => [.. new[] { DomainProject, ContractsProject, ApplicationProject, InfrastructureProject, ApiProject, WorkerProject }.SelectMany(p => Projects[p].GetTypes())];

    public static string? ReportDirectory => Environment.GetEnvironmentVariable("MATERIALS_ARCH_REPORT");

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

    [Fact]
    public void Infrastructure_references_no_AspNetCore()
        => Check(nameof(Infrastructure_references_no_AspNetCore),
            [.. ReferencedAssemblies(InfrastructureProject).Where(name => IsIn(name, "Microsoft.AspNetCore")),
                .. Service.TypeViolations(t => t.Assembly == InfrastructureProject, d => IsIn(d.Namespace, "Microsoft.AspNetCore"))]);

    [Fact]
    public void Amazon_types_are_used_only_in_infrastructure_storage()
        => Check(nameof(Amazon_types_are_used_only_in_infrastructure_storage),
            Service.TypeViolations(t => !IsIn(t.Namespace, StorageNamespace), d => IsIn(d.Namespace, "Amazon")));

    [Fact]
    public void Domain_references_only_the_BCL()
        => Check(nameof(Domain_references_only_the_BCL),
            [.. ReferencedAssemblies(DomainProject).Where(name => !(IsIn(name, "System") || name is "netstandard" or "mscorlib"))]);

    [Fact]
    public void Application_references_no_persistence_host_messaging_or_search_framework()
        => Check(nameof(Application_references_no_persistence_host_messaging_or_search_framework),
            [.. ReferencedAssemblies(ApplicationProject).Where(name => IsPersistenceFramework(name) || IsIn(name, "Microsoft.AspNetCore")
                || IsMessagingFramework(name) || IsIn(name, "Meilisearch") || IsIn(name, "AWSSDK"))]);

    [Fact]
    public void Domain_types_depend_only_on_BCL_and_the_domain()
        => Check(nameof(Domain_types_depend_only_on_BCL_and_the_domain),
            Service.TypeViolations(t => t.Assembly == DomainProject,
                d => !(d.Namespace.Length == 0 || IsIn(d.Namespace, "System") || IsIn(d.Namespace, DomainProject))));

    [Fact]
    public void Catalog_and_Library_domain_and_application_do_not_reference_each_other()
        => Check(nameof(Catalog_and_Library_domain_and_application_do_not_reference_each_other),
            [.. Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace, t.FullName) == Area.Catalog, d => AreaOf(d.Namespace, d.FullName) == Area.Library),
                .. Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace, t.FullName) == Area.Library, d => AreaOf(d.Namespace, d.FullName) == Area.Catalog)]);

    private static readonly string[] LibraryReadFeatures =
        ["Materials.Application.Features.Library.MyLibrary", "Materials.Application.Features.Library.MyCourses"];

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

    [Fact]
    public void Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure()
        => Check(nameof(Catalog_command_handlers_depend_on_no_persistence_framework_and_no_infrastructure),
            Service.TypeViolations(t => t.Assembly == ApplicationProject && AreaOf(t.Namespace, t.FullName) == Area.Catalog && IsWriteSide(t),
                d => IsPersistenceFramework(d.Namespace) || IsIn(d.Namespace, InfrastructureProject) || IsIn(d.Namespace, ApiProject)));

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

    [Fact]
    public void Shared_depends_on_no_area()
        => Check(nameof(Shared_depends_on_no_area),
            Service.TypeViolations(t => AreaOf(t.Namespace, t.FullName) == Area.Shared,
                d => AreaOf(d.Namespace, d.FullName) is Area.Catalog or Area.Library or Area.Persistence));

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

    [Fact]
    public void MassTransit_is_used_only_by_the_messaging_infrastructure_the_write_context_the_worker_and_composition()
        => Check(nameof(MassTransit_is_used_only_by_the_messaging_infrastructure_the_write_context_the_worker_and_composition),
            Service.TypeViolations(t => t.Namespace != Messaging && t.Assembly != WorkerProject && !t.FullName.StartsWith(WriteContext, StringComparison.Ordinal)
                                        && !CompositionTypes.Contains(t.FullName) && !t.FullName.StartsWith("Program", StringComparison.Ordinal),
                d => IsMessagingFramework(d.Namespace)));

    private const string WriteContext = "Materials.Infrastructure.Persistence.Write.MaterialsWriteDbContext";

    [Fact]
    public void Domain_and_application_know_nothing_of_messaging()
        => Check(nameof(Domain_and_application_know_nothing_of_messaging),
            Service.TypeViolations(t => t.Assembly is DomainProject or ApplicationProject,
                d => IsMessagingFramework(d.Namespace) || IsIn(d.Namespace, Messaging)));

    [Fact]
    public void System_initiated_commands_are_not_reachable_from_http()
        => Check(nameof(System_initiated_commands_are_not_reachable_from_http),
            Service.TypeViolations(t => t.Assembly == ApiProject,
                d => d.FullName == typeof(Materials.Application.Features.Library.Quizzes.RecordQuizCompletion.RecordQuizCompletion).FullName
                     || d.FullName == typeof(Materials.Application.Features.Search.RefreshSearchDocument.RefreshSearchDocument).FullName));

    private const string Messaging = "Materials.Infrastructure.Messaging";

    private static bool IsMessagingFramework(string name) => IsIn(name, "MassTransit") || IsIn(name, "RabbitMQ");

    [Theory]
    [InlineData(Area.Catalog)]
    [InlineData(Area.Library)]
    public void Api_of_an_area_depends_only_on_its_application(Area area)
        => Check(nameof(Api_of_an_area_depends_only_on_its_application) + "_" + area,
            Service.TypeViolations(t => t.Assembly == ApiProject && t.FullName != MyLibraryController && AreaOf(t.Namespace, t.FullName) == area,
                d => !(IsAllowedForApi(d.Namespace)
                       || (AreaOf(d.Namespace, d.FullName) == area && (IsIn(d.Namespace, ApiProject) || IsIn(d.Namespace, ApplicationProject))))));

    [Fact]
    public void My_library_controller_depends_only_on_application_and_http_helpers()
        => Check(nameof(My_library_controller_depends_only_on_application_and_http_helpers),
            Service.TypeViolations(t => t.FullName == MyLibraryController,
                d => !(IsAllowedForApi(d.Namespace)
                       || (IsIn(d.Namespace, ApplicationProject) && AreaOf(d.Namespace, d.FullName) is not Area.Shared)
                       || (IsIn(d.Namespace, ApiProject) && AreaOf(d.Namespace, d.FullName) is Area.Catalog))));

    private const string MyLibraryController = "Materials.Api.Controllers.MeLibraryController";

    private static bool IsAllowedForApi(string ns)
        => ns.Length == 0 || IsIn(ns, "System") || IsIn(ns, "Microsoft.AspNetCore") || IsIn(ns, "Microsoft.Extensions")
           || IsIn(ns, "Microsoft.Net.Http.Headers") || IsIn(ns, "MediatR")
           || IsIn(ns, "Materials.Api.Http") || IsIn(ns, "Materials.Api.Auth") || IsIn(ns, "Materials.Domain.BuildingBlocks") || IsIn(ns, DomainCodes)
           || IsIn(ns, "Materials.Application.Paging");

    public enum Area
    {
        Outside,

        Composition,

        Shared,

        Persistence,

        Catalog,

        Library,
    }

    private static readonly string[] CompositionTypes =
    [
        "Materials.Domain.MaterialsDomain", "Materials.Application.MaterialsApplication",
        "Materials.Application.ApplicationServiceCollectionExtensions", "Materials.Infrastructure.DependencyInjection",
        "Materials.Infrastructure.HealthTags", "Materials.Infrastructure.BuildTimeDocumentGeneration",
        "Materials.Infrastructure.Messaging.MessagingModule",
    ];

    private static readonly string[] SharedTypes = ["Materials.Application.MaterialsScopes"];

    private const string DomainCodes = "Materials.Domain.Codes";

    private static readonly string[] SharedNamespaces =
    [
        "Materials.Domain.BuildingBlocks", DomainCodes, "Materials.Application.BuildingBlocks", "Materials.Application.Paging",
        "Materials.Api.Http", "Materials.Api.Auth", "Materials.Api.Health",
    ];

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
