namespace Materials.Infrastructure.Markup;

public static class MarkupErrorCodes
{
    public const string UnknownBlock = "unknown_block";
    public const string UnknownField = "unknown_field";
    public const string MissingField = "missing_field";
    public const string InvalidFieldValue = "invalid_field_value";
    public const string InvalidBlockContent = "invalid_block_content";
    public const string NestedBlock = "nested_block";
    public const string UnclosedBlock = "unclosed_block";
    public const string HtmlNotAllowed = "html_not_allowed";
    public const string H1NotAllowed = "h1_not_allowed";
    public const string HeadingLevelSkipped = "heading_level_skipped";
    public const string CodeNotAllowed = "code_not_allowed";
    public const string TableTooWide = "table_too_wide";
    public const string ListTooDeep = "list_too_deep";
    public const string ImageUrlNotAllowed = "image_url_not_allowed";
    public const string ImageAltMissing = "image_alt_missing";
    public const string LinkSchemeNotAllowed = "link_scheme_not_allowed";
    public const string InlineNotAllowed = "inline_not_allowed";
    public const string GallerySize = "gallery_size";
    public const string InvalidId = "invalid_id";
    public const string DuplicateId = "duplicate_id";
    public const string InvalidCode = "invalid_code";
    public const string BodyTooLarge = "body_too_large";

    /// <summary>Treść przeszła walidację, ale nie dało się z niej wyliczyć wyjścia (błąd po stronie serwisu).</summary>
    public const string InternalError = "internal_error";
}
