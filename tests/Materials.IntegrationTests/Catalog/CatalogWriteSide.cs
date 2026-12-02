using Materials.Api.Controllers.Editorial;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Versions;
using Materials.Application.Features.Workflow;
using Materials.Domain.Common;
using Materials.Infrastructure;
using Materials.Infrastructure.Persistence.Write;
using Materials.Domain.BuildingBlocks;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Strona zapisu katalogu poza kontenerem DI aplikacji (własny zakres, model zapisu z podanym interceptorem): handlery
/// komend pod nazwami dawnych serwisów, żeby testy wyścigów mogły wstrzymać jedno wywołanie na wybranym poleceniu SQL.
/// </summary>
internal sealed class CatalogWriteSide : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    private CatalogWriteSide(string connectionString, IInterceptor interceptor)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Materials"] = connectionString })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddInfrastructure(configuration);
        services.ConfigureDbContext<MaterialsWriteDbContext>(options => options.AddInterceptors(interceptor));
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        ContentVersions = new ContentVersionCommands(_scope.ServiceProvider);
        CourseVersions = new CourseVersionCommands(_scope.ServiceProvider);
        Workflow = new WorkflowCommands(_scope.ServiceProvider);
    }

    public ContentVersionCommands ContentVersions { get; }

    public CourseVersionCommands CourseVersions { get; }

    public WorkflowCommands Workflow { get; }

    public static CatalogWriteSide Create(MaterialsAppFixture fixture, IInterceptor interceptor)
        => Create(fixture.Service<IConfiguration>().GetConnectionString("Materials")!, interceptor);

    public static CatalogWriteSide Create(string connectionString, IInterceptor interceptor) => new(connectionString, interceptor);

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private static T Handler<T>(IServiceProvider services) => ActivatorUtilities.CreateInstance<T>(services);

    internal sealed class ContentVersionCommands(IServiceProvider services)
    {
        public Task<Result<SaveResult>> SaveAsync(Guid versionId, byte[] rowVersion, SaveVersionCommand command, string userId, CancellationToken ct)
            => Handler<SaveVersionHandler>(services).Handle(new SaveVersion(versionId, rowVersion, command, userId, WorkflowCommands.GrantsOf("author")), ct);

        public Task<Result<VersionCreated>> CreateAsync(Guid contentId, string? language, Guid? fromVersionId, string userId, CancellationToken ct)
            => Handler<CreateVersionHandler>(services).Handle(new CreateVersion(contentId, language, fromVersionId, userId), ct);
    }

    internal sealed class CourseVersionCommands(IServiceProvider services)
    {
        public Task<Result<CourseSaveResult>> SaveAsync(Guid versionId, byte[] rowVersion, SaveCourseVersionCommand command, string userId, CancellationToken ct)
            => Handler<SaveCourseVersionHandler>(services).Handle(new SaveCourseVersion(versionId, rowVersion, command, userId, WorkflowCommands.GrantsOf("author")), ct);

        public Task<Result<CourseVersionCreated>> CreateAsync(Guid courseId, string? language, Guid? fromVersionId, string userId, CancellationToken ct)
            => Handler<CreateCourseVersionHandler>(services).Handle(new CreateCourseVersion(courseId, language, fromVersionId, userId), ct);
    }

    internal sealed class WorkflowCommands(IServiceProvider services)
    {
        public Task<Result<TransitionResult>> TransitionCourseAsync(Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
            => Handler<TransitionCourseVersionHandler>(services).Handle(new TransitionCourseVersion(versionId, EnumText.ToText(to), comment, userId, GrantsOf(role)), ct);

        /// <summary>Dawna rola → jej zestaw zakresów → uprawnienia redakcyjne (tak, jak mapuje je API).</summary>
        internal static EditorialGrants GrantsOf(string role)
            => new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [TestIdentity.ScopeClaim(TestIdentity.RoleScopes(role))], "test")).EditorialGrants();
    }
}
