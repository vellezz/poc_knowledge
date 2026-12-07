namespace Media.Domain.BuildingBlocks;

public enum FailureKind
{
    Validation,

    NotFound,

    Conflict,

    BadRequest,

    Forbidden,

    Unauthorized,

    Unavailable,

    TooLarge,
}
