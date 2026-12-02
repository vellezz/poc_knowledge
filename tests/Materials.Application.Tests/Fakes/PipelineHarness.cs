using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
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

    public FakeProcessedClientEventRepository Processed { get; } = new();

    public FakeContentProgressRepository Progresses { get; } = new();

    public FakeEnrollmentRepository Enrollments { get; } = new();

    public FakeFavoriteRepository Favorites { get; } = new();

    public FakeContentRatingRepository Ratings { get; } = new();

    public FakeChecklistStateRepository Checklists { get; } = new();

    public FakeQuizCompletionRepository Quizzes { get; } = new();

    public FakeLearnerRepository Learners { get; } = new();

    public FakeCatalogFacts Catalog { get; } = new();

    /// <summary>Agregaty biblioteki dodane przez komendę są zapisane dopiero przy zapisie jednostki pracy (porzucenie je usuwa).</summary>
    public PipelineHarness()
    {
        UnitOfWork.Saving.AddRange([Processed.Store.Commit, Progresses.Store.Commit, Enrollments.Store.Commit, Favorites.Store.Commit,
            Ratings.Store.Commit, Checklists.Store.Commit, Quizzes.Store.Commit, Learners.Store.Commit]);
        UnitOfWork.Discarding.AddRange([Processed.Store.Discard, Progresses.Store.Discard, Enrollments.Store.Discard, Favorites.Store.Discard,
            Ratings.Store.Discard, Checklists.Store.Discard, Quizzes.Store.Discard, Learners.Store.Discard]);
    }

    /// <summary>Użytkownik z podanymi zakresami (poprzednie zakresy zostają).</summary>
    public PipelineHarness WithScopes(params string[] scopes)
    {
        User.Scopes.UnionWith(scopes);
        return this;
    }

    public async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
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
        services.AddSingleton<IProcessedClientEventRepository>(Processed);
        services.AddSingleton<IContentProgressRepository>(Progresses);
        services.AddSingleton<IEnrollmentRepository>(Enrollments);
        services.AddSingleton<IFavoriteRepository>(Favorites);
        services.AddSingleton<IContentRatingRepository>(Ratings);
        services.AddSingleton<IChecklistStateRepository>(Checklists);
        services.AddSingleton<IQuizCompletionRepository>(Quizzes);
        services.AddSingleton<ICatalogFacts>(Catalog);
        services.AddSingleton<ILearnerRepository>(Learners);
        await using var provider = services.BuildServiceProvider();
        return await provider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);
    }
}
