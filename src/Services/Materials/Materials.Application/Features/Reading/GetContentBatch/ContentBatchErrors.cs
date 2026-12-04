using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Reading.GetContentBatch;

public static class ContentBatchErrors
{
    public const int MaxBatchSize = 100;

    public static readonly Failure TooLarge = QueryParameter.Invalid($"Można pobrać najwyżej {MaxBatchSize} materiałów naraz (ids i slugs łącznie).");
}
