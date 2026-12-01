namespace Bff.Tests.Infrastructure;

/// <summary>Testy integracyjne BFF-ów dzielą jedną instancję serwisu i BFF-ów (<see cref="BffAppFixture"/>).</summary>
[CollectionDefinition("bff")]
public sealed class BffCollection : ICollectionFixture<BffAppFixture>;
