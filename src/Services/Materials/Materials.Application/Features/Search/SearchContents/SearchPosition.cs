namespace Materials.Application.Features.Search.SearchContents;

public sealed record SearchPosition(int Offset)
{
    public const int MaxOffset = 100_000;

    public bool IsInRange => Offset is >= 0 and <= MaxOffset;
}
