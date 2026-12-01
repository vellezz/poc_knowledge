namespace Materials.Activity.Domain.Progress;

/// <summary>
/// Warunek ukończenia materiału w wersji: wszystkie ustawione warunki muszą być spełnione — próg czytania oraz zaliczenie
/// każdego wymaganego quizu. Próg czytania istnieje tylko, gdy ustawiony jest procent: <c>ProgressPercent ≥ RequiredPercent</c>
/// i, jeśli ustawiony, <c>TimeSpentSec ≥ RequiredSeconds</c> (sumy użytkownika dla materiału, ze wszystkich języków); sam
/// minimalny czas nie jest warunkiem. Wersja bez procentu i bez wymaganych quizów nigdy się nie kończy.
/// </summary>
/// <remarks>Repozytorium dostaje próg czytania jako warunek <c>UPDATE</c>, a liczbę zaliczonych quizów liczy blokującym odczytem.</remarks>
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

    /// <summary>Czy zaliczono wszystkie wymagane quizy (<paramref name="passedRequired"/>: ile wymaganych quizów użytkownik zaliczył).</summary>
    public bool QuizzesSatisfied(int passedRequired) => passedRequired >= RequiredQuizzes.Count;

    /// <summary>Czy próg czytania jest spełniony (prawda, gdy wersja go nie ma).</summary>
    public bool ReadingSatisfied(int progressPercent, long timeSpentSec)
        => (RequiredPercent is not { } percent || progressPercent >= percent)
           && (RequiredSeconds is not { } seconds || timeSpentSec >= seconds);

    /// <summary>Czy stan <paramref name="progress"/> i zaliczone quizy użytkownika spełniają warunek.</summary>
    public bool IsSatisfiedBy(ProgressSnapshot progress, IReadOnlyCollection<Guid> completedQuizzes)
        => CanComplete
           && QuizzesSatisfied(RequiredQuizzes.Count(completedQuizzes.Contains))
           && ReadingSatisfied(progress.ProgressPercent, progress.TimeSpentSec);
}
