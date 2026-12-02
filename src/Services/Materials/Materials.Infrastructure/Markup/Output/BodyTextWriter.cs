using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Model;

namespace Materials.Infrastructure.Markup.Output;

internal static class BodyTextWriter
{
    public static string Write(IEnumerable<Block> blocks) =>
        string.Join("\n", blocks.Select(FallbackText.ForSearch).Where(text => !string.IsNullOrWhiteSpace(text)));
}
