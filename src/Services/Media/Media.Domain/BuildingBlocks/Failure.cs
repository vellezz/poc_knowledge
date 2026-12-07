namespace Media.Domain.BuildingBlocks;

public sealed record Failure(FailureKind Kind, string Code, string Message, IReadOnlyList<ValidationError> Errors)
{
    public IReadOnlyDictionary<string, object> Details { get; init; } = new Dictionary<string, object>();

    public const string ValidationFailedCode = "validation_failed";
    public const string NotFoundCode = "not_found";
    public const string ForbiddenCode = "forbidden";
    public const string UnauthorizedCode = "unauthorized";

    public static Failure Validation(IReadOnlyList<ValidationError> errors)
        => new(FailureKind.Validation, ValidationFailedCode, "Dane nie przeszły walidacji.", errors);

    public static Failure Validation(ValidationError error) => Validation([error]);

    public static Failure NotFound(string message) => new(FailureKind.NotFound, NotFoundCode, message, []);

    public static Failure Conflict(string code, string message) => new(FailureKind.Conflict, code, message, []);

    public static Failure Conflict(string code, string message, IReadOnlyList<ValidationError> errors)
        => new(FailureKind.Conflict, code, message, errors);

    public static Failure Conflict(string code, string message, string detailKey, object detailValue)
        => new(FailureKind.Conflict, code, message, []) { Details = new Dictionary<string, object> { [detailKey] = detailValue } };

    public static Failure Forbidden(string message) => new(FailureKind.Forbidden, ForbiddenCode, message, []);

    public static Failure Unauthorized(string message) => new(FailureKind.Unauthorized, UnauthorizedCode, message, []);

    public static Failure BadRequest(string code, string message) => new(FailureKind.BadRequest, code, message, []);

    public static Failure TooLarge(string code, string message) => new(FailureKind.TooLarge, code, message, []);

    public static Failure Unavailable(string code, string message) => new(FailureKind.Unavailable, code, message, []);
}
