using System.Reflection;

namespace Materials.Infrastructure;

public static class BuildTimeDocumentGeneration
{
    public static bool IsActive { get; } = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}
