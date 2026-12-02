using Materials.Domain.Contents;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

public sealed record Body
{
    private Body(string markdown, string json, string text, int formatVersion, int schemaVersion)
    {
        Markdown = markdown;
        Json = json;
        Text = text;
        FormatVersion = formatVersion;
        SchemaVersion = schemaVersion;
    }

    public string Markdown { get; }

    public string Json { get; }

    public string Text { get; }

    public int FormatVersion { get; }

    public int SchemaVersion { get; }

    public static Body From(MarkupResult markup)
    {
        if (!markup.IsValid)
        {
            throw new ArgumentException("Zapisać można tylko poprawną treść.", nameof(markup));
        }

        return new Body(markup.Markdown, markup.BodyJson, markup.BodyText, MarkupFormat.FormatVersion, MarkupFormat.SchemaVersion);
    }

    public Body Copy() => new(Markdown, Json, Text, FormatVersion, SchemaVersion);
}
