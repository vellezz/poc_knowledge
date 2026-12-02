using System.Runtime.CompilerServices;
using Materials.Infrastructure.Events;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests.Infrastructure;

internal static class TestDb
{
    public static MaterialsDbContext Create(string connectionString)
    {
        var options = new DbContextOptionsBuilder<MaterialsDbContext>();
        MaterialsDbContext.Configure(options, connectionString);
        return new MaterialsDbContext(options.Options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }

    public static T Seed<T>(this MaterialsDbContext db, object values) where T : class
    {
        var entity = (T)Activator.CreateInstance(typeof(T), nonPublic: true)!;
        var entry = db.Entry(entity);
        var given = values.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(values));
        if (entry.Metadata.FindPrimaryKey() is { Properties: [var key] } && !given.ContainsKey(key.Name))
            given[key.Name] = Guid.CreateVersion7();

        foreach (var (name, value) in given)
        {
            if (entry.Metadata.FindComplexProperty(name) is { } complex)
                SetComplex(entry.ComplexProperty(name), complex, value!);
            else
                entry.Property(name).CurrentValue = Model(entry.Metadata.FindProperty(name)!, value);
        }

        entry.State = EntityState.Added;
        return entity;
    }

    private static void SetComplex(ComplexPropertyEntry entry, IComplexProperty complex, object values)
    {
        entry.CurrentValue = RuntimeHelpers.GetUninitializedObject(complex.ClrType);
        foreach (var part in values.GetType().GetProperties())
            entry.Property(part.Name).CurrentValue = Model(complex.ComplexType.FindProperty(part.Name)!, part.GetValue(values));
    }

    private static object? Model(IProperty property, object? value)
        => value is null || (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType).IsInstanceOfType(value)
            ? value
            : property.GetTypeMapping().Converter!.ConvertFromProvider(value);
}
