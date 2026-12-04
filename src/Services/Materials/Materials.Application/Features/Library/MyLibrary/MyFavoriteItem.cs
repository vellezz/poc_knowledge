using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Library.MyLibrary;

// Kind tells what the favourite is: a content comes with the reader's state of it, a course with its summary alone.
public sealed record MyFavoriteItem(string Kind, ContentSummary? Content, ContentStateDto? State, CourseSummary? Course);
