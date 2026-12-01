using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Wynik operacji obiegu: nowy stan, <c>PublishedAt</c> i <c>rowVersion</c> wersji.</summary>
public sealed record TransitionResult(Guid VersionId, string State, DateTimeOffset? PublishedAt, string RowVersion)
{
    /// <summary>Stan <paramref name="version"/> w chwili wywołania; <c>rowVersion</c> jest końcowy dopiero po zapisie.</summary>
    internal static TransitionResult Of<TId>(EditorialVersion<TId> version)
        where TId : struct, IEquatable<TId>, IStronglyTypedId
        => new(version.Id.Value, EnumText.ToText(version.State), version.PublishedAt, Convert.ToBase64String(version.RowVersion));
}
