namespace Materials.Api.Requests;

/// <summary>Co usunąć z kosza na stałe.</summary>
/// <param name="Ids">Identyfikatory pozycji z kosza; brak oznacza cały kosz.</param>
public sealed record PurgeBinRequest(IReadOnlyCollection<Guid>? Ids);
