namespace Materials.Application.Common;

/// <summary>The order of a list of materials or courses.</summary>
public enum ListSort
{
    /// <summary>Changed most recently first.</summary>
    Updated,
    UpdatedAsc,
    Title,
    TitleDesc,
    /// <summary>The nearest review day of a published version first; without such a day last.</summary>
    Review,
}
