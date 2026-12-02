using FluentValidation;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

internal sealed class RecordProgressValidator : AbstractValidator<RecordProgressCommand>
{
    public RecordProgressValidator()
    {
        RuleFor(c => c.ProgressPercent).InclusiveBetween(0, ContentProgress.MaxPercent);
        RuleFor(c => c.Position).GreaterThanOrEqualTo(0);
        RuleFor(c => c.TimeSpentSecDelta).InclusiveBetween(0, ContentProgress.MaxSecondsPerReport);
    }
}
