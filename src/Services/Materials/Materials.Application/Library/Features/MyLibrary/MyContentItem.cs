using Materials.Application.Features.Reading;

namespace Materials.Application.Library.Features.MyLibrary;

/// <summary>Pozycja list „moje”: streszczenie materiału (widocznego dla żądania) i stan użytkownika.</summary>
public sealed record MyContentItem(ContentSummary Content, ContentStateDto State);
