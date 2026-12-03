using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.Contents;

public static class ContentErrors
{
    public static Failure NotFound(Guid contentId) => Failure.NotFound($"Materiał {contentId} nie istnieje.");

    public static readonly Failure UnknownType = Failure.Validation(
        ValidationError.ForField("type", CatalogErrorCodes.InvalidValue, "Typ to article, lesson, audio albo video."));

    public static Failure SlugTaken(Slug slug) => Failure.Conflict(CatalogErrorCodes.SlugTaken, $"Slug '{slug}' jest już zajęty.");

    public static Failure CheckedByQuiz(IReadOnlyCollection<Guid> quizIds)
        => Failure.Conflict(CatalogErrorCodes.QuizReferenceExists, "Materiał sprawdza quiz. Usuń najpierw quiz (albo odwołanie do niego).",
            "codes", quizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal).ToList());

    public static Failure UsedInCourse(IReadOnlyCollection<Guid> courseIds)
        => Failure.Conflict(CatalogErrorCodes.UsedInCourse, "Materiał jest lekcją w kursie. Usuń najpierw lekcję z kursu.",
            "courseIds", courseIds.Order().ToList());
}
