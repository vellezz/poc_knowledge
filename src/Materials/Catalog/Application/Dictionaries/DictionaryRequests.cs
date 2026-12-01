using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

// --- tagi ---
public sealed record UpsertTag(string Code, string Language, TagInput Input) : IRequest<Result<Upserted<TagDto>>>;
public sealed record GetTag(string Code, string Language) : IRequest<Result<TagDto>>;
public sealed record ListTags(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TagDto>>>;
public sealed record DeleteTag(string Code, string Language) : IRequest<Result<Done>>;

// --- osoby ---
public sealed record UpsertPerson(string Code, string Language, PersonInput Input) : IRequest<Result<Upserted<PersonDto>>>;
public sealed record GetPerson(string Code, string Language) : IRequest<Result<PersonDto>>;
public sealed record ListPersons(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<PersonDto>>>;
public sealed record DeletePerson(string Code, string Language) : IRequest<Result<Done>>;

// --- pojęcia ---
public sealed record UpsertTerm(string Code, string Language, TermInput Input) : IRequest<Result<Upserted<TermDto>>>;
public sealed record GetTerm(string Code, string Language) : IRequest<Result<TermDto>>;
public sealed record ListTerms(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TermDto>>>;
public sealed record DeleteTerm(string Code, string Language) : IRequest<Result<Done>>;

// --- experience i języki ---
public sealed record UpsertExperience(string Code, ExperienceInput Input) : IRequest<Result<Upserted<ExperienceDto>>>;
public sealed record ListExperiences : IRequest<Result<ItemList<ExperienceDto>>>;
public sealed record DeleteExperience(string Code) : IRequest<Result<Done>>;
public sealed record UpsertLanguage(string Code, LanguageInput Input) : IRequest<Result<Upserted<LanguageDto>>>;
public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
public sealed record DeleteLanguage(string Code) : IRequest<Result<Done>>;

internal sealed class TagRequestHandlers(TagService service)
    : IRequestHandler<UpsertTag, Result<Upserted<TagDto>>>, IRequestHandler<GetTag, Result<TagDto>>,
      IRequestHandler<ListTags, Result<Page<TagDto>>>, IRequestHandler<DeleteTag, Result<Done>>
{
    public Task<Result<Upserted<TagDto>>> Handle(UpsertTag r, CancellationToken ct) => service.UpsertAsync(r.Code, r.Language, r.Input, ct);
    public Task<Result<TagDto>> Handle(GetTag r, CancellationToken ct) => service.GetAsync(r.Code, r.Language, ct);
    public Task<Result<Page<TagDto>>> Handle(ListTags r, CancellationToken ct) => service.ListAsync(r.Language, r.Cursor, r.Limit, ct);
    public Task<Result<Done>> Handle(DeleteTag r, CancellationToken ct) => service.DeleteAsync(r.Code, r.Language, ct);
}

internal sealed class PersonRequestHandlers(PersonService service)
    : IRequestHandler<UpsertPerson, Result<Upserted<PersonDto>>>, IRequestHandler<GetPerson, Result<PersonDto>>,
      IRequestHandler<ListPersons, Result<Page<PersonDto>>>, IRequestHandler<DeletePerson, Result<Done>>
{
    public Task<Result<Upserted<PersonDto>>> Handle(UpsertPerson r, CancellationToken ct) => service.UpsertAsync(r.Code, r.Language, r.Input, ct);
    public Task<Result<PersonDto>> Handle(GetPerson r, CancellationToken ct) => service.GetAsync(r.Code, r.Language, ct);
    public Task<Result<Page<PersonDto>>> Handle(ListPersons r, CancellationToken ct) => service.ListAsync(r.Language, r.Cursor, r.Limit, ct);
    public Task<Result<Done>> Handle(DeletePerson r, CancellationToken ct) => service.DeleteAsync(r.Code, r.Language, ct);
}

internal sealed class TermRequestHandlers(TermService service)
    : IRequestHandler<UpsertTerm, Result<Upserted<TermDto>>>, IRequestHandler<GetTerm, Result<TermDto>>,
      IRequestHandler<ListTerms, Result<Page<TermDto>>>, IRequestHandler<DeleteTerm, Result<Done>>
{
    public Task<Result<Upserted<TermDto>>> Handle(UpsertTerm r, CancellationToken ct) => service.UpsertAsync(r.Code, r.Language, r.Input, ct);
    public Task<Result<TermDto>> Handle(GetTerm r, CancellationToken ct) => service.GetAsync(r.Code, r.Language, ct);
    public Task<Result<Page<TermDto>>> Handle(ListTerms r, CancellationToken ct) => service.ListAsync(r.Language, r.Cursor, r.Limit, ct);
    public Task<Result<Done>> Handle(DeleteTerm r, CancellationToken ct) => service.DeleteAsync(r.Code, r.Language, ct);
}

internal sealed class DictionaryRequestHandlers(DictionaryService service)
    : IRequestHandler<UpsertExperience, Result<Upserted<ExperienceDto>>>, IRequestHandler<ListExperiences, Result<ItemList<ExperienceDto>>>,
      IRequestHandler<DeleteExperience, Result<Done>>, IRequestHandler<UpsertLanguage, Result<Upserted<LanguageDto>>>,
      IRequestHandler<ListLanguages, Result<ItemList<LanguageDto>>>, IRequestHandler<DeleteLanguage, Result<Done>>
{
    public Task<Result<Upserted<ExperienceDto>>> Handle(UpsertExperience r, CancellationToken ct) => service.UpsertExperienceAsync(r.Code, r.Input, ct);
    public Task<Result<ItemList<ExperienceDto>>> Handle(ListExperiences r, CancellationToken ct) => service.ListExperiencesAsync(ct);
    public Task<Result<Done>> Handle(DeleteExperience r, CancellationToken ct) => service.DeleteExperienceAsync(r.Code, ct);
    public Task<Result<Upserted<LanguageDto>>> Handle(UpsertLanguage r, CancellationToken ct) => service.UpsertLanguageAsync(r.Code, r.Input, ct);
    public Task<Result<ItemList<LanguageDto>>> Handle(ListLanguages r, CancellationToken ct) => service.ListLanguagesAsync(ct);
    public Task<Result<Done>> Handle(DeleteLanguage r, CancellationToken ct) => service.DeleteLanguageAsync(r.Code, ct);
}
