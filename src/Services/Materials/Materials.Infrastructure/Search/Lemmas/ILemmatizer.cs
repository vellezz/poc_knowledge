namespace Materials.Infrastructure.Search.Lemmas;

public interface ILemmatizer
{
    IReadOnlyList<string> Lemmas(string word);
}

public sealed class NoLemmatizer : ILemmatizer
{
    public static readonly NoLemmatizer Instance = new();

    private NoLemmatizer()
    {
    }

    public IReadOnlyList<string> Lemmas(string word) => [];
}
