namespace Materials.Api.Requests;

/// <summary>Ciało <c>POST /v1/catalog/contents/batch</c>: identyfikatory albo slugi materiałów.</summary>
/// <param name="Ids">Identyfikatory materiałów.</param>
/// <param name="Slugs">Slugi materiałów.</param>
public sealed record ContentBatchRequest(IReadOnlyList<Guid>? Ids = null, IReadOnlyList<string>? Slugs = null);
