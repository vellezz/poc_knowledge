namespace Materials.Domain.Markup;

public interface IMarkupProcessor
{
    MarkupResult Process(string markdown);
}
