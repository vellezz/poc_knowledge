namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Komenda, którą po przegranej współbieżności wolno wykonać jeszcze raz na świeżym stanie: wszystkie jej reguły sprawdza
/// agregat przy każdym wykonaniu (także zgodność z <c>If-Match</c> klienta). Potok ponawia ją ograniczoną liczbę razy;
/// komenda bez tego znacznika po pierwszej przegranej kończy się konfliktem.
/// </summary>
public interface IRerunnableCommand;
