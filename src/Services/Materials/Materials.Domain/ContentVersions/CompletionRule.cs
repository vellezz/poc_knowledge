using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.ContentVersions;

public sealed record CompletionRule
{
    public const int MinPercent = 1;
    public const int MaxPercent = 100;
    public const int MinSeconds = 0;

    private CompletionRule(int? percent, int? minSec)
    {
        Percent = percent;
        MinSec = minSec;
    }

    public static CompletionRule None { get; } = new(null, null);

    public int? Percent { get; }

    public int? MinSec { get; }

    public static Result<CompletionRule> Create(int? percent, int? minSec)
    {
        List<ValidationError> errors =
        [
            .. FieldRules.Between("completionPercent", percent, MinPercent, MaxPercent),
            .. FieldRules.AtLeast("completionMinSec", minSec, MinSeconds),
        ];
        if (errors.Count > 0) return Failure.Validation(errors);
        return new CompletionRule(percent, minSec);
    }
}
