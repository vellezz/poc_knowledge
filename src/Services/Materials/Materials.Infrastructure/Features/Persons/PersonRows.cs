using Materials.Application.Features.Persons;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Persons;

/// <summary>Wiersz osoby jako DTO panelu (wspólne dla wpisu i listy): zdjęcie jako base62.</summary>
internal static class PersonRows
{
    public static PersonDto ToDto(PersonRow p)
        => new(p.Code, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
