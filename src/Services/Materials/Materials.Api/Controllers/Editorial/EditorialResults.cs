using Materials.Api.Http;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Dictionaries;
using Materials.Application.Features.Versions;
using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>
/// Kształty odpowiedzi sukcesu redakcji (projekcje dla <see cref="ApiControllerBase"/>): adresy utworzonych zasobów,
/// <c>ETag</c> z <c>rowVersion</c> wersji (odczytanej po zapisie), upsert słownika jako 201 albo 200.
/// </summary>
internal static class EditorialResults
{
    public const string Root = "/v1/editorial";

    public static IResult CreatedContent(Guid id) => TypedResults.Created($"{Root}/contents/{id}", new CreatedResponse(id));

    public static IResult CreatedCourse(Guid id) => TypedResults.Created($"{Root}/courses/{id}", new CreatedResponse(id));

    public static IResult NoContent() => TypedResults.NoContent();

    /// <summary>Lista bez stronicowania w kopercie <c>{ items }</c>.</summary>
    public static IResult Items<T>(IReadOnlyList<T> items) => TypedResults.Ok(new ItemList<T>(items));

    public static IResult CreatedVersion(HttpResponse response, VersionDetail created)
    {
        response.Headers.ETag = $"\"{created.RowVersion}\"";
        return TypedResults.Created($"{Root}/versions/{created.Id}", new VersionCreatedResponse(created.Id, created.VersionNo, created.RowVersion));
    }

    public static IResult CreatedCourseVersion(HttpResponse response, CourseVersionDetail created)
    {
        response.Headers.ETag = $"\"{created.RowVersion}\"";
        return TypedResults.Created($"{Root}/course-versions/{created.Id}", new VersionCreatedResponse(created.Id, created.VersionNo, created.RowVersion));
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

    public static IResult SavedVersion(HttpResponse response, VersionDetail saved)
    {
        response.Headers.ETag = $"\"{saved.RowVersion}\"";
        return TypedResults.Ok(new SavedVersionResponse(saved.RowVersion, saved.BodyMarkdown, saved.IsStale));
    }

    public static IResult SavedCourseVersion(HttpResponse response, CourseVersionDetail saved)
    {
        response.Headers.ETag = $"\"{saved.RowVersion}\"";
        return TypedResults.Ok(new SavedCourseVersionResponse(saved.RowVersion, saved.IsStale));
    }

    /// <summary>201 z adresem rekordu, gdy powstał; 200, gdy nadpisano istniejący.</summary>
    public static IResult Upserted<T>(HttpRequest request, Upserted<T> result)
        => result.Created ? TypedResults.Created(request.Path.Value, result.Value) : TypedResults.Ok(result.Value);
}
