namespace Materials.Domain.Library.Learners;

/// <summary>Materiał ukończony przez użytkownika i czas ukończenia.</summary>
public sealed record CompletedContent(Guid ContentId, DateTimeOffset CompletedAt);
