using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>Przejście dopuszczone dla konkretnego wykonawcy, z komentarzem po normalizacji (obcięty, pusty to brak).</summary>
public sealed record WorkflowStep(WorkflowTransition Transition, EditorialActor Actor, string? Comment)
{
    public VersionState From => Transition.From;

    public VersionState To => Transition.To;

    /// <summary>Wartość <c>ReviewComment</c> po przejściu, gdy przejście ją ustawia (przy czyszczeniu i bez zmiany: <c>null</c>).</summary>
    public string? NewReviewComment => Transition.ReviewComment == ReviewCommentChange.Set ? Comment : null;
}
