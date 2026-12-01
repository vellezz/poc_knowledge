using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Shared.Auth;
using Materials.Shared.Domain;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>
/// Panel redakcyjny: słowniki — tagi, osoby i pojęcia (kod + język), experience, języki.
/// Zmienia editor i operator (D5), czyta każda rola panelu.
/// </summary>
public static class AdminDictionaryEndpoints
{
    public static IEndpointRouteBuilder MapAdminDictionaryEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead);

        MapCodeLanguage<TagInput, TagDto>(admin, "tags",
            (code, language, input) => new UpsertTag(code, language, input),
            (code, language) => new GetTag(code, language),
            (language, cursor, limit) => new ListTags(language, cursor, limit),
            (code, language) => new DeleteTag(code, language));
        MapCodeLanguage<PersonInput, PersonDto>(admin, "persons",
            (code, language, input) => new UpsertPerson(code, language, input),
            (code, language) => new GetPerson(code, language),
            (language, cursor, limit) => new ListPersons(language, cursor, limit),
            (code, language) => new DeletePerson(code, language));
        MapCodeLanguage<TermInput, TermDto>(admin, "terms",
            (code, language, input) => new UpsertTerm(code, language, input),
            (code, language) => new GetTerm(code, language),
            (language, cursor, limit) => new ListTerms(language, cursor, limit),
            (code, language) => new DeleteTerm(code, language));

        admin.MapGet("/experiences", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListExperiences(), ct)).ToHttp(TypedResults.Ok));
        admin.MapPut("/experiences/{code}", async (string code, ExperienceInput input, HttpRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpsertExperience(code, input), ct)).ToHttp(r => Upserted(request, r)))
            .RequireAuthorization(Policies.Editor);
        admin.MapDelete("/experiences/{code}", async (string code, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteExperience(code), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(Policies.Editor);

        admin.MapGet("/languages", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListLanguages(), ct)).ToHttp(TypedResults.Ok));
        admin.MapPut("/languages/{code}", async (string code, LanguageInput input, HttpRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpsertLanguage(code, input), ct)).ToHttp(r => Upserted(request, r)))
            .RequireAuthorization(Policies.Editor);
        admin.MapDelete("/languages/{code}", async (string code, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteLanguage(code), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(Policies.Editor);

        return app;
    }

    /// <summary>Komplet tras dla słownika „kod + język”: lista, odczyt, utwórz-lub-nadpisz, usunięcie.</summary>
    private static void MapCodeLanguage<TInput, TDto>(
        RouteGroupBuilder admin, string name,
        Func<string, string, TInput, IRequest<Result<Upserted<TDto>>>> upsert,
        Func<string, string, IRequest<Result<TDto>>> get,
        Func<string?, string?, int?, IRequest<Result<Shared.Paging.Page<TDto>>>> list,
        Func<string, string, IRequest<Result<Done>>> delete)
    {
        admin.MapGet($"/{name}", async (string? language, string? cursor, int? limit, ISender sender, CancellationToken ct) =>
            (await sender.Send(list(language, cursor, limit), ct)).ToHttp(TypedResults.Ok));
        admin.MapGet($"/{name}/{{code}}/{{language}}", async (string code, string language, ISender sender, CancellationToken ct) =>
            (await sender.Send(get(code, language), ct)).ToHttp(TypedResults.Ok));
        admin.MapPut($"/{name}/{{code}}/{{language}}", async (string code, string language, TInput input, HttpRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(upsert(code, language, input), ct)).ToHttp(r => Upserted(request, r)))
            .RequireAuthorization(Policies.Editor);
        admin.MapDelete($"/{name}/{{code}}/{{language}}", async (string code, string language, ISender sender, CancellationToken ct) =>
                (await sender.Send(delete(code, language), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(Policies.Editor);
    }

    /// <summary>201 z adresem rekordu, gdy powstał; 200, gdy nadpisano istniejący.</summary>
    private static IResult Upserted<T>(HttpRequest request, Upserted<T> result)
        => result.Created ? TypedResults.Created(request.Path.Value, result.Value) : TypedResults.Ok(result.Value);
}
