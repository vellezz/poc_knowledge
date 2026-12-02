using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Conversion;

/// <summary>
/// Experience and language codes in the write and read models: a value object in C#, the same text in the column. A
/// convention rather than a converter per property, because these codes sit in many tables of both models.
/// </summary>
internal static class DictionaryCodeConventions
{
    public static void Apply(ModelConfigurationBuilder builder)
    {
        builder.Properties<ExperienceCode>().HaveConversion<ExperienceCodeConverter>();
        builder.Properties<LanguageCode>().HaveConversion<LanguageCodeConverter>();
    }
}
