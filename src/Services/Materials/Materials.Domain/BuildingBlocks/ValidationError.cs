namespace Materials.Domain.BuildingBlocks;

public sealed record ValidationError(string Code, string Message, int? Line = null, string? Field = null)
{
    public static ValidationError ForField(string field, string code, string message) => new(code, message, Field: field);

    public static ValidationError ForLine(int line, string code, string message) => new(code, message, Line: line);
}
