namespace Materials.Activity.Domain.ClientEvents;

/// <summary>Wynik <see cref="ClientEvent.Parse"/>: zdarzenie albo powód pominięcia.</summary>
public sealed record ClientEventParse(ClientEvent? Event, string? IgnoredReason)
{
    public static ClientEventParse Accepted(ClientEvent e) => new(e, null);

    public static ClientEventParse Ignored(string reason) => new(null, reason);
}
