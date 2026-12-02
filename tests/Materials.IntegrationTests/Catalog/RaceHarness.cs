namespace Materials.IntegrationTests.Catalog;

/// <summary>Wspólne narzędzia deterministycznych testów wyścigów: limit czasu bramki wstrzymującej zapis.</summary>
internal static class RaceHarness
{
    public static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);
}
