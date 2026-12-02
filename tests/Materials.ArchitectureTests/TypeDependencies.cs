using System.Collections.Concurrent;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Materials.ArchitectureTests;

/// <summary>
/// Zależności typów zestawu odczytane z IL (sygnatury, atrybuty, ciała metod): kompilator pilnuje granic między projektami,
/// ale nie między obszarami (Katalog, Biblioteka, ContextMap) wewnątrz warstwy, więc robią to testy architektury. Typy zagnieżdżone i wygenerowane
/// przez kompilator (domknięcia, maszyny stanów) liczą się jako zależności typu, w którym są zadeklarowane.
/// </summary>
internal sealed class TypeDependencies
{
    private static readonly ConcurrentDictionary<string, TypeDependencies> Cache = new();

    private TypeDependencies(IReadOnlyList<TypeInfo> types) => Types = types;

    /// <summary>Typy najwyższego poziomu zestawu (zestawów).</summary>
    public IReadOnlyList<TypeInfo> Types { get; }

    public static TypeDependencies Of(Assembly assembly)
        => Cache.GetOrAdd(assembly.Location, Read);

    /// <summary>Typy kilku zestawów naraz (np. wszystkich projektów serwisu).</summary>
    public static TypeDependencies Of(params IEnumerable<Assembly> assemblies)
        => new([.. assemblies.SelectMany(a => Of(a).Types)]);

    /// <summary>Typy z przestrzeni <paramref name="subject"/>, które zależą od typu z przestrzeni <paramref name="forbidden"/>.</summary>
    public IReadOnlyList<string> Violations(Func<string, bool> subject, Func<string, bool> forbidden)
        => TypeViolations(t => subject(t.Namespace), d => forbidden(d.Namespace));

    /// <summary>Typy spełniające <paramref name="subject"/>, które zależą od typu spełniającego <paramref name="forbidden"/>.</summary>
    public IReadOnlyList<string> TypeViolations(Func<TypeInfo, bool> subject, Func<Dependency, bool> forbidden)
        => Types
            .Where(subject)
            .Select(t => (t.FullName, Offending: t.Dependencies.Where(forbidden).Select(d => d.FullName).Order(StringComparer.Ordinal).ToList()))
            .Where(t => t.Offending.Count > 0)
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => $"{t.FullName} -> {string.Join(", ", t.Offending)}")
            .ToList();

    /// <summary>Czy przestrzeń nazw to <paramref name="root"/> albo jej podprzestrzeń.</summary>
    public static bool IsIn(string ns, string root)
        => ns == root || ns.StartsWith(root + ".", StringComparison.Ordinal);

    private static TypeDependencies Read(string path)
    {
        using var resolver = new LoadedAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(path)!);
        using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
        var types = new List<TypeInfo>();
        foreach (var type in module.Types.Where(t => t.Name != "<Module>"))
        {
            var collector = new Collector();
            collector.Visit(type);
            collector.Found.Remove((type.Namespace, type.FullName));
            types.Add(new TypeInfo(module.Assembly.Name.Name, type.FullName, type.Namespace, collector.Found.Select(d => new Dependency(d.Namespace, d.FullName)).ToList()));
        }
        return new TypeDependencies(types);
    }

    /// <summary>
    /// Argumenty atrybutów typu wyliczeniowego (np. <c>LogLevel</c>) wymagają odczytu zestawu z definicją wyliczenia;
    /// zestawy współdzielonych frameworków nie leżą obok testowanego zestawu, więc ładuje je środowisko testów.
    /// </summary>
    private sealed class LoadedAssemblyResolver : DefaultAssemblyResolver
    {
        public override AssemblyDefinition Resolve(AssemblyNameReference name)
        {
            try
            {
                return base.Resolve(name);
            }
            catch (AssemblyResolutionException)
            {
                var location = Assembly.Load(new AssemblyName(name.FullName)).Location;
                var assembly = AssemblyDefinition.ReadAssembly(location, new ReaderParameters { AssemblyResolver = this });
                RegisterAssembly(assembly);
                return assembly;
            }
        }
    }

    internal sealed record TypeInfo(string Assembly, string FullName, string Namespace, IReadOnlyList<Dependency> Dependencies);

    internal sealed record Dependency(string Namespace, string FullName);

    private sealed class Collector
    {
        public HashSet<(string Namespace, string FullName)> Found { get; } = [];

        public void Visit(TypeDefinition type)
        {
            Add(type.BaseType);
            foreach (var i in type.Interfaces)
            {
                Add(i.InterfaceType);
                Attributes(i.CustomAttributes);
            }
            GenericParameters(type.GenericParameters);
            Attributes(type.CustomAttributes);

            foreach (var field in type.Fields)
            {
                Add(field.FieldType);
                Attributes(field.CustomAttributes);
            }
            foreach (var property in type.Properties)
            {
                Add(property.PropertyType);
                Attributes(property.CustomAttributes);
            }
            foreach (var @event in type.Events)
            {
                Add(@event.EventType);
                Attributes(@event.CustomAttributes);
            }
            foreach (var method in type.Methods)
                Visit(method);
            foreach (var nested in type.NestedTypes)
                Visit(nested);
        }

        private void Visit(MethodDefinition method)
        {
            Add(method.ReturnType);
            Attributes(method.CustomAttributes);
            Attributes(method.MethodReturnType.CustomAttributes);
            GenericParameters(method.GenericParameters);
            foreach (var parameter in method.Parameters)
            {
                Add(parameter.ParameterType);
                Attributes(parameter.CustomAttributes);
            }
            foreach (var o in method.Overrides)
                Add(o);

            if (!method.HasBody)
                return;
            foreach (var variable in method.Body.Variables)
                Add(variable.VariableType);
            foreach (var handler in method.Body.ExceptionHandlers)
                Add(handler.CatchType);
            foreach (var instruction in method.Body.Instructions)
            {
                switch (instruction.Operand)
                {
                    case TypeReference t: Add(t); break;
                    case MethodReference m: Add(m); break;
                    case FieldReference f: Add(f.DeclaringType); Add(f.FieldType); break;
                    case CallSite c:
                        Add(c.ReturnType);
                        foreach (var p in c.Parameters)
                            Add(p.ParameterType);
                        break;
                }
            }
        }

        private void GenericParameters(IEnumerable<GenericParameter> parameters)
        {
            foreach (var parameter in parameters)
            {
                foreach (var constraint in parameter.Constraints)
                    Add(constraint.ConstraintType);
                Attributes(parameter.CustomAttributes);
            }
        }

        private void Attributes(IEnumerable<CustomAttribute> attributes)
        {
            foreach (var attribute in attributes)
            {
                Add(attribute.AttributeType);
                foreach (var argument in attribute.ConstructorArguments)
                    Argument(argument);
                foreach (var named in attribute.Fields.Concat(attribute.Properties))
                    Argument(named.Argument);
            }
        }

        private void Argument(CustomAttributeArgument argument)
        {
            Add(argument.Type);
            switch (argument.Value)
            {
                case TypeReference t: Add(t); break;
                case CustomAttributeArgument inner: Argument(inner); break;
                case CustomAttributeArgument[] items:
                    foreach (var item in items)
                        Argument(item);
                    break;
            }
        }

        private void Add(MethodReference method)
        {
            Add(method.DeclaringType);
            Add(method.ReturnType);
            foreach (var parameter in method.Parameters)
                Add(parameter.ParameterType);
            if (method is GenericInstanceMethod generic)
            {
                foreach (var argument in generic.GenericArguments)
                    Add(argument);
            }
        }

        private void Add(TypeReference? type)
        {
            switch (type)
            {
                case null:
                case GenericParameter:
                    return;
                case GenericInstanceType generic:
                    Add(generic.ElementType);
                    foreach (var argument in generic.GenericArguments)
                        Add(argument);
                    return;
                case FunctionPointerType pointer:
                    Add(pointer.ReturnType);
                    foreach (var parameter in pointer.Parameters)
                        Add(parameter.ParameterType);
                    return;
                case RequiredModifierType required:
                    Add(required.ModifierType);
                    Add(required.ElementType);
                    return;
                case OptionalModifierType optional:
                    Add(optional.ModifierType);
                    Add(optional.ElementType);
                    return;
                case TypeSpecification specification: // tablica, wskaźnik, referencja
                    Add(specification.ElementType);
                    return;
            }

            while (type.DeclaringType is not null)
                type = type.DeclaringType;
            Found.Add((type.Namespace, type.FullName));
        }
    }
}
