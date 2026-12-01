using Materials.Catalog.Application.Features.Courses;
using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Application.Features.Versions;
using Materials.Shared.Domain;
using Materials.Shared.Http;

namespace Materials.Catalog.Api.Editorial;

/// <summary>
/// Kształty odpowiedzi sukcesu redakcji (projekcje dla <see cref="ApiControllerBase"/>): adresy utworzonych zasobów,
/// <c>ETag</c> z <c>rowVersion</c> wersji, upsert słownika jako 201 albo 200.
/// </summary>
internal static class EditorialResults
{
    public const string Root = "/v1/editorial";

    public static IResult CreatedContent(Guid id) => TypedResults.Created($"{Root}/contents/{id}", new CreatedResponse(id));

    public static IResult CreatedCourse(Guid id) => TypedResults.Created($"{Root}/courses/{id}", new CreatedResponse(id));

    public static IResult NoContent(Done _) => TypedResults.NoContent();

    /// <summary>Lista bez stronicowania w kopercie <c>{ items }</c>.</summary>
    public static IResult Items<T>(IReadOnlyList<T> items) => TypedResults.Ok(new ItemList<T>(items));

    public static IResult CreatedVersion(HttpResponse response, VersionCreated created)
    {
        response.Headers.ETag = IfMatch.ETag(created.RowVersion);
        return TypedResults.Created($"{Root}/versions/{created.Id}",
            new VersionCreatedResponse(created.Id, created.VersionNo, Convert.ToBase64String(created.RowVersion)));
    }

    public static IResult CreatedCourseVersion(HttpResponse response, CourseVersionCreated created)
    {
        response.Headers.ETag = IfMatch.ETag(created.RowVersion);
        return TypedResults.Created($"{Root}/course-versions/{created.Id}",
            new VersionCreatedResponse(created.Id, created.VersionNo, Convert.ToBase64String(created.RowVersion)));
    }

    public static IResult Version(HttpResponse response, VersionDetail version)
    {
        response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(version);
    }

    public static IResult CourseVersion(HttpResponse response, CourseVersionDetail version)
    {
        response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(version);
    }

    public static IResult SavedVersion(HttpResponse response, SaveResult saved)
    {
        response.Headers.ETag = IfMatch.ETag(saved.RowVersion);
        return TypedResults.Ok(new SavedVersionResponse(Convert.ToBase64String(saved.RowVersion), saved.BodyMarkdown, saved.IsStale));
    }

    public static IResult SavedCourseVersion(HttpResponse response, CourseSaveResult saved)
    {
        response.Headers.ETag = IfMatch.ETag(saved.RowVersion);
        return TypedResults.Ok(new SavedCourseVersionResponse(Convert.ToBase64String(saved.RowVersion), saved.IsStale));
    }

    /// <summary>201 z adresem rekordu, gdy powstał; 200, gdy nadpisano istniejący.</summary>
    public static IResult Upserted<T>(HttpRequest request, Upserted<T> result)
        => result.Created ? TypedResults.Created(request.Path.Value, result.Value) : TypedResults.Ok(result.Value);
}
