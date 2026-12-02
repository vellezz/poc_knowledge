extern alias worker;
using System.Reflection;
using Materials.Application;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Application.Features.Search.RefreshSearchDocument;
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

    [Theory]
    [InlineData(DomainProject)]
    [InlineData(ContractsProject)]
    [InlineData(ApplicationProject, DomainProject, ContractsProject)]
    [InlineData(InfrastructureProject, DomainProject, ContractsProject, ApplicationProject)]
    [InlineData(ApiProject, DomainProject, ContractsProject, ApplicationProject, InfrastructureProject)]
    [InlineData(WorkerProject, DomainProject, ContractsProject, ApplicationProject, InfrastructureProject)]
    public void Project_references_only_the_projects_below_it(string project, params string[] allowed)
        => ReferencedAssemblies(project).Where(name => IsIn(name, "Materials") && !allowed.Contains(name)).Should().BeEmpty();

    [Fact]
    public void Domain_references_only_the_BCL()
        => ReferencedAssemblies(DomainProject).Where(name => !(IsIn(name, "System") || name is "netstandard" or "mscorlib")).Should().BeEmpty();

    [Fact]
    public void Application_references_no_persistence_host_messaging_or_search_framework()
        => ReferencedAssemblies(ApplicationProject)
            .Where(name => IsIn(name, "Microsoft.EntityFrameworkCore") || IsIn(name, "Microsoft.Data.SqlClient") || IsIn(name, "Microsoft.AspNetCore")
                           || IsIn(name, "MassTransit") || IsIn(name, "RabbitMQ") || IsIn(name, "Meilisearch") || IsIn(name, "AWSSDK"))
            .Should().BeEmpty();

    [Fact]
    public void Amazon_types_are_used_only_in_infrastructure_storage()
        => Service.TypeViolations(t => !IsIn(t.Namespace, "Materials.Infrastructure.Storage"), d => IsIn(d.Namespace, "Amazon")).Should().BeEmpty();

    [Fact]
    public void Catalog_and_Library_domain_and_application_do_not_reference_each_other()
        => Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace) == Area.Catalog, d => AreaOf(d.Namespace) == Area.Library)
            .Concat(Service.TypeViolations(t => IsAreaIsolated(t) && AreaOf(t.Namespace) == Area.Library, d => AreaOf(d.Namespace) == Area.Catalog))
            .Should().BeEmpty();

    [Fact]
    public void Use_cases_leave_transactions_and_saving_to_the_pipeline()
        => Service.TypeViolations(t => t.Assembly == ApplicationProject && IsIn(t.Namespace, "Materials.Application.Features"),
                d => d.FullName.StartsWith("Materials.Application.BuildingBlocks.IUnitOfWork", StringComparison.Ordinal))
            .Should().BeEmpty();

    [Fact]
    public void System_initiated_commands_are_not_reachable_from_http()
        => Service.TypeViolations(t => t.Assembly == ApiProject,
                d => d.FullName == typeof(RecordQuizCompletionCommand).FullName || d.FullName == typeof(RefreshSearchDocumentCommand).FullName)
            .Should().BeEmpty();

    private enum Area
    {
        Shared,

        Catalog,

        Library,
    }

    private static readonly string[] LibraryReadFeatures =
        ["Materials.Application.Features.Library.MyLibrary", "Materials.Application.Features.Library.MyCourses"];

    private static readonly string[] SharedNamespaces =
        ["Materials.Domain.BuildingBlocks", "Materials.Domain.Codes", "Materials.Application.BuildingBlocks", "Materials.Application.Paging"];

    private static bool IsAreaIsolated(TypeDependencies.TypeInfo type)
        => type.Assembly == DomainProject
           || (type.Assembly == ApplicationProject && !LibraryReadFeatures.Any(root => IsIn(type.Namespace, root))
               && !IsIn(type.Namespace, "Materials.Application.IntegrationEvents"));

    private static Area AreaOf(string ns)
    {
        if (!(IsIn(ns, DomainProject) || IsIn(ns, ApplicationProject))) return Area.Shared;
        if (ns is DomainProject or ApplicationProject or "Materials.Application.Features" || SharedNamespaces.Any(root => IsIn(ns, root))) return Area.Shared;
        return IsIn(ns, "Materials.Domain.Library") || IsIn(ns, "Materials.Application.Features.Library") ? Area.Library : Area.Catalog;
    }

    private static IEnumerable<string> ReferencedAssemblies(string project)
        => Projects[project].GetReferencedAssemblies().Select(a => a.Name!);
}
