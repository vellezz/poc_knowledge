namespace Materials.Api.Requests;

/// <summary>Ciało <c>POST /v1/catalog/contents/batch</c>: identyfikatory materiałów.</summary>
/// <param name="Ids">Identyfikatory materiałów.</param>
public sealed record ContentBatchRequest(IReadOnlyList<Guid>? Ids = null);
