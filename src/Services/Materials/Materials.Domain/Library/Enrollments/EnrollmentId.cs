using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments;

public readonly record struct EnrollmentId(Guid Value) : IStronglyTypedId<EnrollmentId>
{
    public static EnrollmentId New() => new(Guid.CreateVersion7());

    public static EnrollmentId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
