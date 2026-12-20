using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>The place of an image that has to stay visible when it is cut to another shape: fractions of its width and height.</summary>
public readonly record struct FocalPoint
{
    private FocalPoint(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; }

    public double Y { get; }

    public static Result<FocalPoint> Create(double x, double y)
        => x is >= 0 and <= 1 && y is >= 0 and <= 1
            ? new FocalPoint(Math.Round(x, 4), Math.Round(y, 4))
            : Failure.Validation(ValidationError.ForField("focalPoint", MediaErrorCodes.InvalidValue, "Punkt skupienia to dwie liczby od 0 do 1."));

    public static FocalPoint FromStored(double x, double y) => new(x, y);
}
