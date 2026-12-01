using System.Collections.Concurrent;
using System.Reflection;
using Mono.Cecil;

namespace Materials.Tests.Architecture;

/// <summary>Wywołania metod w ciałach metod zestawu (z IL): kto (typ najwyższego poziomu) woła którą metodę którego typu.</summary>
internal static class CallSites
{
    private static readonly ConcurrentDictionary<string, IReadOnlyList<CallSite>> Cache = new();

    public static IReadOnlyList<CallSite> Of(Assembly assembly) => Cache.GetOrAdd(assembly.Location, Read);

    private static IReadOnlyList<CallSite> Read(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        var calls = new List<CallSite>();
        foreach (var type in module.Types)
            Collect(type, type.FullName, calls);
        return calls;
    }

    private static void Collect(TypeDefinition type, string caller, List<CallSite> calls)
    {
        foreach (var method in type.Methods.Where(m => m.HasBody))
        {
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction.Operand is MethodReference called)
                    calls.Add(new CallSite(caller, called.DeclaringType.Namespace, called.DeclaringType.Name, called.Name));
            }
        }

        foreach (var nested in type.NestedTypes)
            Collect(nested, caller, calls);
    }

    internal sealed record CallSite(string Caller, string DeclaringNamespace, string DeclaringType, string Method);
}
