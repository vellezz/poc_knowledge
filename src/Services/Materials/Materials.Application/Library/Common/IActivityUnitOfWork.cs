using Materials.Application.BuildingBlocks;

namespace Materials.Application.Library.Common;

/// <summary>
/// Jednostka pracy zapisów Aktywności: zmiany agregatów, wiersze stanu i wiadomości outboxa z ich zdarzeń domenowych w jednym
/// zapisie; jawna transakcja zdarzenia klienta (albo kroku zaliczenia quizu), w której repozytoria zajmują wiersze w stałej kolejności.
/// </summary>
public interface IActivityUnitOfWork : IUnitOfWork;
