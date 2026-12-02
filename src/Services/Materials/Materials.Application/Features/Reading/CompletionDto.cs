namespace Materials.Application.Features.Reading;

public sealed record CompletionDto(int? Percent, int? MinSec, IReadOnlyList<string> RequiredQuizCodes);
