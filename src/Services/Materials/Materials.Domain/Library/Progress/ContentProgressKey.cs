using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

/// <summary>Tożsamość postępu: użytkownik i materiał (jeden stan na parę, wspólny dla języków).</summary>
public readonly record struct ContentProgressKey(UserId UserId, Guid ContentId);
