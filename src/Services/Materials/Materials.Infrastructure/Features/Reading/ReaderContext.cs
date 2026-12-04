using Materials.Domain.Codes;

namespace Materials.Infrastructure.Features.Reading;

internal sealed record ReaderContext(ExperienceCode Experience, LanguageCode Language, string Collation);
