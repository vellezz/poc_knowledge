namespace Materials.Application.Tests.Fakes;

/// <summary>Agregaty dodane przez komendę trafiają do <see cref="Items"/> dopiero przy zapisie jednostki pracy; porzucenie je usuwa.</summary>
internal sealed class PendingList<T>
{
    private readonly List<T> _pending = [];

    public List<T> Items { get; } = [];

    public void Add(T item) => _pending.Add(item);

    public void Commit()
    {
        Items.AddRange(_pending);
        _pending.Clear();
    }

    public void Discard() => _pending.Clear();
}
