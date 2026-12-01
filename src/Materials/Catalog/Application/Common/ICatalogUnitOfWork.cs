using Materials.Shared.Application;

namespace Materials.Catalog.Application.Common;

/// <summary>Jednostka pracy zapisów katalogu (agregaty, dziennik obiegu i outbox w jednym zapisie).</summary>
public interface ICatalogUnitOfWork : IUnitOfWork;
