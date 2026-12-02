using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Conversion;

internal static class DictionaryCodeConventions
{
    public static void Apply(ModelConfigurationBuilder builder)
    {
        builder.Properties<ExperienceCode>().HaveConversion<ExperienceCodeConverter>();
        builder.Properties<LanguageCode>().HaveConversion<LanguageCodeConverter>();
    }
}
