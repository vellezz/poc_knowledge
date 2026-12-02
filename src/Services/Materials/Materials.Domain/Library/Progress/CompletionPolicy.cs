namespace Materials.Domain.Library.Progress;

public sealed class CompletionPolicy
{
    private CompletionPolicy(int? requiredPercent, int? requiredSeconds, IReadOnlyList<Guid> requiredQuizzes)
    {
        RequiredPercent = requiredPercent;
        RequiredSeconds = requiredSeconds;
        RequiredQuizzes = requiredQuizzes;
    }

    public int? RequiredPercent { get; }

    public int? RequiredSeconds { get; }

    public IReadOnlyList<Guid> RequiredQuizzes { get; }

    public bool CanComplete => RequiredPercent is not null || RequiredQuizzes.Count > 0;

    public static CompletionPolicy Create(int? completionPercent, int? completionMinSec, IEnumerable<Guid> requiredQuizIds)
        => new(completionPercent, completionPercent is null ? null : completionMinSec, [.. requiredQuizIds.Distinct()]);

    public bool ReadingSatisfiedBy(int progressPercent, long timeSpentSec)
        => (RequiredPercent is not { } percent || progressPercent >= percent)
           && (RequiredSeconds is not { } seconds || timeSpentSec >= seconds);

    public bool IsSatisfiedBy(int progressPercent, long timeSpentSec, int passedRequiredQuizzes)
        => CanComplete && passedRequiredQuizzes >= RequiredQuizzes.Count && ReadingSatisfiedBy(progressPercent, timeSpentSec);
}
