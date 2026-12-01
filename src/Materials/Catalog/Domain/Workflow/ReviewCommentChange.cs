namespace Materials.Catalog.Domain.Workflow;

/// <summary>Skutek przejścia dla komentarza recenzji zapisanego w wersji.</summary>
public enum ReviewCommentChange
{
    Keep,

    /// <summary>Odrzucenie: komentarz przejścia staje się komentarzem recenzji.</summary>
    Set,

    /// <summary>Ponowne wysłanie do recenzji: poprzedni komentarz recenzji znika.</summary>
    Clear,
}
