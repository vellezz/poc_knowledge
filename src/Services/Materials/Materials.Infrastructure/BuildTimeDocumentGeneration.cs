using System.Reflection;

namespace Materials.Infrastructure;

/// <summary>
/// Czy proces to generator dokumentu OpenAPI przy budowaniu (<c>GetDocument.Insider</c> uruchamia aplikację Api bez
/// konfiguracji środowiska). Wtedy magistrala nie jest rejestrowana — dokument nie potrzebuje brokera (jak we wzorcu).
/// </summary>
public static class BuildTimeDocumentGeneration
{
    public static bool IsActive { get; } = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}
