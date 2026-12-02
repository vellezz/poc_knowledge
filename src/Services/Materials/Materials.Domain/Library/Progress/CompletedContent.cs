namespace Materials.Domain.Library.Progress;

/// <summary>Materiał ukończony przez użytkownika i czas ukończenia (fakt z postępu, dla warunku ukończenia kursu).</summary>
public sealed record CompletedContent(Guid ContentId, DateTimeOffset CompletedAt);
