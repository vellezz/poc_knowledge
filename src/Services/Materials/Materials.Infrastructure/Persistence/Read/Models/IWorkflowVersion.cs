using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>
/// Wersja objęta obiegiem redakcyjnym (materiał albo kurs): pola, na których działają przejścia i zapis szkicu.
/// Interfejs nie jest mapowaniem — EF zna te właściwości z konfiguracji encji.
/// </summary>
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

/// <summary>Rodzic wersji (materiał albo kurs) na liście panelu: klucz i czas ostatniej zmiany.</summary>
public interface IListedParent
{
    Guid Id { get; }
    string Slug { get; }
    DateTimeOffset UpdatedAt { get; }
}
