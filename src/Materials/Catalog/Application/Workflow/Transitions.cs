using Materials.Catalog.Domain.Model;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Role panelu (D4), tak jak trafiają w claimie <c>role</c>.</summary>
public static class WorkflowRoles
{
    public const string Author = "author";
    public const string Reviewer = "reviewer";
    public const string Editor = "editor";
    public const string Operator = "operator";
}

/// <summary>Jedno dozwolone przejście obiegu: skąd, dokąd, kto może je wykonać i czy wymaga komentarza.</summary>
public sealed record Transition(VersionState From, VersionState To, IReadOnlyList<string> Roles, bool RequiresComment = false);

/// <summary>
/// Tabela przejść obiegu — jedyne miejsce, które mówi, co wolno (D5). Taka sama dla wersji materiału i wersji kursu;
/// wszystko, czego tu nie ma, to <c>invalid_transition</c>. Stan <c>withdrawn</c> jest końcowy.
/// </summary>
public static class Transitions
{
    private static readonly string[] Submitters = [WorkflowRoles.Author, WorkflowRoles.Editor, WorkflowRoles.Operator];
    private static readonly string[] Reviewers = [WorkflowRoles.Reviewer, WorkflowRoles.Operator];
    private static readonly string[] Publishers = [WorkflowRoles.Editor, WorkflowRoles.Operator];

    public static IReadOnlyList<Transition> All { get; } =
    [
        new(VersionState.Draft, VersionState.InReview, Submitters),
        new(VersionState.InReview, VersionState.Approved, Reviewers),
        new(VersionState.InReview, VersionState.Draft, Reviewers, RequiresComment: true),
        new(VersionState.Approved, VersionState.Published, Publishers),
        new(VersionState.Approved, VersionState.Draft, Publishers),
        new(VersionState.Published, VersionState.Withdrawn, Publishers),
    ];

    public static Transition? Find(VersionState from, VersionState to)
        => All.FirstOrDefault(t => t.From == from && t.To == to);
}
