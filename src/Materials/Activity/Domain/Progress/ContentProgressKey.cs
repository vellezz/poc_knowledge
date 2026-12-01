using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.Progress;

/// <summary>Tożsamość postępu: użytkownik i materiał (jeden stan na parę, wspólny dla języków).</summary>
public readonly record struct ContentProgressKey(UserId UserId, Guid ContentId);
