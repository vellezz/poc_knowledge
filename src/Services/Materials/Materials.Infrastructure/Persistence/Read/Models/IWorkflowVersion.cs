using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

public interface IWorkflowVersion
{
    Guid Id { get; }
    LanguageCode Language { get; }
    string Title { get; }
    VersionState State { get; }
    string? ReviewComment { get; }
    DateTimeOffset? PublishedAt { get; }
    byte[] RowVersion { get; }
}

public interface IListedParent
{
    Guid Id { get; }
    string Slug { get; }
    DateTimeOffset UpdatedAt { get; }
}
