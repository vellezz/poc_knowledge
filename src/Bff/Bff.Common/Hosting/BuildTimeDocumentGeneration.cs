namespace Bff.Common.Hosting;

internal static class BuildTimeDocumentGeneration
{
    public static bool IsRunning => System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}
