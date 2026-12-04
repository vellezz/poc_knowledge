namespace Materials.Infrastructure.Markup.Validation;

internal readonly record struct InlineRules(string? PlainTextRule, bool ImagesAllowed, bool InsideLink, bool TaskListAllowed)
{
    public static InlineRules Text => new(null, false, false, false);
    public static InlineRules TextWithImages => Text with { ImagesAllowed = true };
    public static InlineRules Plain(string rule) => Text with { PlainTextRule = rule };
}
