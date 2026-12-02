namespace Materials.Domain.Library.Progress;

/// <summary>
/// Warunek ukończenia materiału w wersji: wszystkie ustawione warunki muszą być spełnione — próg czytania oraz zaliczenie
/// każdego wymaganego quizu. Próg czytania istnieje tylko, gdy ustawiony jest procent: <c>ProgressPercent ≥ RequiredPercent</c>
/// i, jeśli ustawiony, <c>TimeSpentSec ≥ RequiredSeconds</c> (sumy użytkownika dla materiału, ze wszystkich języków); sam
/// minimalny czas nie jest warunkiem. Wersja bez procentu i bez wymaganych quizów nigdy się nie kończy.
/// </summary>
public sealed class CompletionPolicy
{
    private CompletionPolicy(int? requiredPercent, int? requiredSeconds, IReadOnlyList<Guid> requiredQuizzes)
    {
        RequiredPercent = requiredPercent;
        RequiredSeconds = requiredSeconds;
        RequiredQuizzes = requiredQuizzes;
    }

    /// <summary>Procent progu czytania albo <c>null</c> (bez progu czytania).</summary>
    public int? RequiredPercent { get; }

    /// <summary>Minimalny czas progu czytania; <c>null</c>, gdy nieustawiony albo gdy nie ma progu czytania.</summary>
    public int? RequiredSeconds { get; }

    /// <summary>Wymagane quizy, bez powtórzeń.</summary>
    public IReadOnlyList<Guid> RequiredQuizzes { get; }

    /// <summary>Czy wersja w ogóle ma warunek ukończenia.</summary>
    public bool CanComplete => RequiredPercent is not null || RequiredQuizzes.Count > 0;

    public static CompletionPolicy Create(int? completionPercent, int? completionMinSec, IEnumerable<Guid> requiredQuizIds)
        => new(completionPercent, completionPercent is null ? null : completionMinSec, [.. requiredQuizIds.Distinct()]);

    /// <summary>Czy próg czytania jest spełniony (zawsze, gdy wersja go nie ma).</summary>
    public bool ReadingSatisfiedBy(int progressPercent, long timeSpentSec)
        => (RequiredPercent is not { } percent || progressPercent >= percent)
           && (RequiredSeconds is not { } seconds || timeSpentSec >= seconds);

    /// <summary>
    /// Czy postęp (<paramref name="progressPercent"/>, <paramref name="timeSpentSec"/>) i liczba zaliczonych wymaganych quizów
    /// (<paramref name="passedRequiredQuizzes"/>) spełniają warunek.
    /// </summary>
    public bool IsSatisfiedBy(int progressPercent, long timeSpentSec, int passedRequiredQuizzes)
        => CanComplete && passedRequiredQuizzes >= RequiredQuizzes.Count && ReadingSatisfiedBy(progressPercent, timeSpentSec);
}
