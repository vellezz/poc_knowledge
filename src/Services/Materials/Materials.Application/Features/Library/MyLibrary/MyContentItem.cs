using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Library.MyLibrary;

/// <summary>Pozycja list „moje”: streszczenie materiału (widocznego dla żądania) i stan użytkownika.</summary>
public sealed record MyContentItem(ContentSummary Content, ContentStateDto State);
