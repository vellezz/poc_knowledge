namespace Materials.Application.BuildingBlocks;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ContractNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
