using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Tags;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Usunięcie twarde, zablokowane, gdy tag ma wersja nieusuniętego materiału.</summary>
internal sealed class DeleteTagHandler(ITagRepository tags, ICatalogUnitOfWork unitOfWork) : IRequestHandler<DeleteTag, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteTag request, CancellationToken ct)
    {
        var tag = await tags.FindAsync(request.Code, request.Language, ct);
        if (tag is null)
        {
            return DictionaryFailures.TagNotFound(request.Code, request.Language);
        }

        var deletion = tag.Delete(await tags.IsUsedByLiveContentAsync(tag, ct));
        if (!deletion.IsSuccess)
        {
            return deletion;
        }

        tags.Remove(tag);
        await unitOfWork.SaveChangesAsync(ct);
        return Done.Value;
    }
}
