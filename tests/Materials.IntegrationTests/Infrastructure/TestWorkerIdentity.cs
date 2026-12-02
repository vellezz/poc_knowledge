namespace Materials.IntegrationTests.Infrastructure;

/// <summary>
/// Zastępstwo Workera w hoście Api testów: zakres, który wywoła <see cref="UseSystem"/>, dostaje tożsamość systemową
/// (jak konsument w <c>Materials.Worker</c>); każdy inny — użytkownika z tokenu żądania. Produkcyjne Api nie ma tej furtki.
/// </summary>
internal sealed class TestWorkerIdentity
{
    public bool IsSystem { get; private set; }

    public void UseSystem() => IsSystem = true;
}
