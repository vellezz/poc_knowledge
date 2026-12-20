using System.Globalization;
using System.Text;

namespace Media.Domain;

/// <summary>Keys of the objects of a file: its folder, a readable name made of the original one, and its code, which makes it unique.</summary>
public static class MediaKey
{
    public const int MaxLength = 200;

    private const int NameMaxLength = 60;

    /// <summary>Whether a browser that opens the object as a page would run what is written in it. Such an object is only ever handed
    /// out to be saved; in a picture of a page it shows all the same.</summary>
    public static bool RunsScripts(string key) => key.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);

    public static string ForFile(MediaFolder folder, string? fileName, MediaContentType type, MediaCode code)
    {
        return Make(folder.Value, fileName, type, code);
    }

    /// <summary>The key of a file that takes the place of another one: in the same folder, never under the same key.</summary>
    public static string ForReplacement(string replacedKey, string? fileName, MediaContentType type)
        => Make(replacedKey[..replacedKey.LastIndexOf('/')], fileName, type, MediaCode.New());

    public static string Subtitles(string fileKey, LanguageCode language) => Path.ChangeExtension(fileKey, $".{language.Value}.vtt");

    /// <summary>The MP4 made of an audio file on its way to Vimeo.</summary>
    public static string Converted(string fileKey) => Path.ChangeExtension(fileKey, ".converted.mp4");

    private static string Make(string folder, string? fileName, MediaContentType type, MediaCode unique)
    {
        var name = Readable(fileName);
        if (name.Length == 0) name = type.Kind.ToString().ToLowerInvariant();
        return $"{folder}/{name}-{unique}{type.Extension}";
    }

    // Only a-z, 0-9 and single hyphens remain, so a name is safe in a path, in an address and in every storage.
    private static string Readable(string? fileName)
    {
        if (fileName is null) return string.Empty;
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        var dot = name.LastIndexOf('.');
        if (dot > 0) name = name[..dot];

        var readable = new StringBuilder();
        foreach (var c in name.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c)) readable.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && readable is not [] and not [.., '-']) readable.Append('-');
            if (readable.Length == NameMaxLength) break;
        }

        return readable.ToString().TrimEnd('-');
    }
}
