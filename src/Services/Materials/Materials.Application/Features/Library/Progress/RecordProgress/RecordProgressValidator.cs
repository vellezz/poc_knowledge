using FluentValidation;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

/// <summary>Zakresy zgłoszonych wartości (każda opcjonalna): procent 0–100, pozycja nieujemna, przyrost czasu 0 – doba.</summary>
internal sealed class RecordProgressValidator : AbstractValidator<RecordProgress>
{
    public RecordProgressValidator()
    {
        RuleFor(c => c.ProgressPercent).InclusiveBetween(0, ContentProgress.MaxPercent);
        RuleFor(c => c.Position).GreaterThanOrEqualTo(0);
        RuleFor(c => c.TimeSpentSecDelta).InclusiveBetween(0, ContentProgress.MaxSecondsPerReport);
    }
}
