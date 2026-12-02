using Materials.Application.BuildingBlocks;

namespace Materials.Application.Common;

/// <summary>Jednostka pracy zapisów katalogu (agregaty, dziennik obiegu i outbox w jednym zapisie).</summary>
public interface ICatalogUnitOfWork : IUnitOfWork;
