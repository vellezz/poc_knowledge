using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Persons;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Usunięcie twarde, zablokowane, gdy osobę ma wersja nieusuniętego materiału.</summary>
internal sealed class DeletePersonHandler(IPersonRepository persons, ICatalogUnitOfWork unitOfWork) : IRequestHandler<DeletePerson, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeletePerson request, CancellationToken ct)
    {
        var person = await persons.FindAsync(request.Code, request.Language, ct);
        if (person is null)
        {
            return DictionaryFailures.PersonNotFound(request.Code, request.Language);
        }

        var deletion = person.Delete(await persons.IsUsedByLiveContentAsync(person, ct));
        if (!deletion.IsSuccess)
        {
            return deletion;
        }

        persons.Remove(person);
        await unitOfWork.SaveChangesAsync(ct);
        return Done.Value;
    }
}
