namespace Media.Application;

public static class MediaScopes
{
    public const string Read = "media.read";

    public const string Write = "media.write";

    public const string Delete = "media.delete";

    public const string Access = "media.access";

    public static IReadOnlyList<string> All { get; } = [Read, Write, Delete, Access];
}
