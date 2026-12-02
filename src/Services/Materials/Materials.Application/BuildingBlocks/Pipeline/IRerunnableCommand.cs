namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Komenda, którą po przegranej współbieżności wolno wykonać jeszcze raz na świeżym stanie: nie niesie wersji wiersza
/// widzianej przez klienta, a wszystkie jej reguły sprawdza agregat przy każdym wykonaniu. Potok ponawia ją ograniczoną
/// liczbę razy; komenda bez tego znacznika po pierwszej przegranej kończy się konfliktem.
/// </summary>
public interface IRerunnableCommand;
