using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Próg ukończenia materiału ustawiony w wersji: procent przewinięcia i minimalny czas. Trzecią częścią warunku
/// ukończenia są quizy wymagane do ukończenia (wiersze spisu odwołań wersji).
/// </summary>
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

    /// <summary>Próg z pól komendy; porażka wymienia każde pole poza zakresem.</summary>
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
}
