using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>Parametry <c>experience</c> i <c>language</c> żądania czytelnika ze słownikami Katalogu.</summary>
internal sealed class CheckRequestCodesHandler(ReaderDictionary dictionary) : IRequestHandler<CheckRequestCodes, Result<Done>>
{
    public async Task<Result<Done>> Handle(CheckRequestCodes request, CancellationToken ct)
        => await dictionary.CheckAsync(request.Experience, request.Language, request.LanguageRequired, ct) is { } failure
            ? failure
            : Done.Value;
}
