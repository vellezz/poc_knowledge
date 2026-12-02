using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;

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
        var errors = new List<ValidationError>();
        if (percent is < MinPercent or > MaxPercent)
        {
            errors.Add(ValidationError.ForField("completionPercent", CatalogErrorCodes.OutOfRange, $"Wartość musi być od {MinPercent} do {MaxPercent}."));
        }

        if (minSec < MinSeconds)
        {
            errors.Add(ValidationError.ForField("completionMinSec", CatalogErrorCodes.OutOfRange, $"Wartość musi być co najmniej {MinSeconds}."));
        }

        return errors.Count == 0 ? new CompletionRule(percent, minSec) : Failure.Validation(errors);
    }

    public static bool IsValidPercent(int? percent) => percent is null or (>= MinPercent and <= MaxPercent);

    public static bool IsValidMinSec(int? minSec) => minSec is null or >= MinSeconds;

    public static CompletionRule FromValidated(int? percent, int? minSec)
    {
        if (!IsValidPercent(percent) || !IsValidMinSec(minSec))
        {
            throw new ArgumentOutOfRangeException(nameof(percent), "Próg ukończenia nie przeszedł walidacji wejścia.");
        }

        return new CompletionRule(percent, minSec);
    }
}
