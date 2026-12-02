namespace Bff.Common.Hosting;

/// <summary>
/// Generowanie OpenAPI przy budowaniu (GetDocument.Insider) uruchamia host bez konfiguracji wdrożenia — wtedy
/// konfiguracja tokenów i adresów serwisów nie jest sprawdzana przy starcie (dokumentu nie dotyczy).
/// </summary>
internal static class BuildTimeDocumentGeneration
{
    public static bool IsRunning => System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}
