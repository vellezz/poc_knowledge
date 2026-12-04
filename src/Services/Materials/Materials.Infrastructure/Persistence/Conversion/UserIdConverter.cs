using Materials.Domain.Library.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class UserIdConverter()
    : ValueConverter<UserId, string>(id => id.Value, value => UserId.FromStored(value));
