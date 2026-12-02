using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Application.Tests.Fakes;

/// <summary>
/// Prawdziwy potok MediatR warstwy aplikacji (Logging → Authorization → Validation → Transaction i handlery komend) na
/// atrapach repozytoriów, jednostki pracy, użytkownika i zegara.
/// </summary>
internal sealed class PipelineHarness
{
    public FakeUnitOfWork UnitOfWork { get; } = new();

    public FakeCurrentUser User { get; } = new();

    public FakeClock Clock { get; } = new();

    public FakeContentRepository Contents { get; } = new();

    public FakeContentVersionRepository Versions { get; } = new();

    public FakeCourseRepository Courses { get; } = new();

    public FakeCourseVersionRepository CourseVersions { get; } = new();

    public FakeTagRepository Tags { get; } = new();

    public FakePersonRepository Persons { get; } = new();

    public FakeTermRepository Terms { get; } = new();

    public FakeExperienceRepository Experiences { get; } = new();

    public FakeLanguageRepository Languages { get; } = new();

    /// <summary>Użytkownik z podanymi zakresami (poprzednie zakresy zostają).</summary>
    public PipelineHarness WithScopes(params string[] scopes)
    {
        User.Scopes.UnionWith(scopes);
        return this;
    }

    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MaterialsApplication).Assembly));
        services.AddApplicationPipeline();
        services.AddSingleton<IUnitOfWork>(UnitOfWork);
        services.AddSingleton<IPersistenceErrors, FakePersistenceErrors>();
        services.AddSingleton<ICurrentUser>(User);
        services.AddSingleton<IClock>(Clock);
        services.AddSingleton<IContentRepository>(Contents);
        services.AddSingleton<IContentVersionRepository>(Versions);
        services.AddSingleton<ICourseRepository>(Courses);
        services.AddSingleton<ICourseVersionRepository>(CourseVersions);
        services.AddSingleton<ITagRepository>(Tags);
        services.AddSingleton<IPersonRepository>(Persons);
        services.AddSingleton<ITermRepository>(Terms);
        services.AddSingleton<IExperienceRepository>(Experiences);
        services.AddSingleton<ILanguageRepository>(Languages);
        services.AddSingleton<IReferenceDirectory, FakeReferenceDirectory>();
        services.AddSingleton<IMarkupProcessor, FakeMarkupProcessor>();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);
    }
}
