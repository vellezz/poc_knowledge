using Materials.Catalog.Domain.Markup;

namespace Materials.Tests.Domain.Markup;

/// <summary>
/// Identyfikatory zewnętrzne używane w testach: stałe GUID-y próbki ze specyfikacji w postaci base62
/// (<see cref="ExternalId"/>) oraz proste, poprawne identyfikatory ogólnego użytku.
/// </summary>
internal static class SampleIds
{
    public static readonly Guid FazySnuGuid = Guid.Parse("3f2a9c14-7b5e-4d08-9a61-c2e8f0b47d13");
    public static readonly Guid Oddech478Guid = Guid.Parse("a81d5e07-2c94-4f3b-8e16-5d0b7a93c4f2");
    public static readonly Guid RelaksacjaWieczornaGuid = Guid.Parse("5c7e0b3a-91d2-4a68-b4f5-e3a1d8062c97");
    public static readonly Guid Sypialnia1Guid = Guid.Parse("d4093f68-ae21-47c5-9b83-0f6e2a15d7b4");
    public static readonly Guid Sypialnia2Guid = Guid.Parse("1b6fa2d9-3e87-4c50-a7d4-9c8153e0b6fa");
    public static readonly Guid DziennikSnuPdfGuid = Guid.Parse("e92c47b1-5a03-4d9e-8f27-b6d4c1a08e35");
    public static readonly Guid SenQuiz1Guid = Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c");

    // Postać base62 tych GUID-ów, policzona niezależnie od kodeka (BigInteger poza repozytorium); sprawdza ją ExternalIdTests.
    public const string FazySnu = "1vBzKnY4HTEUe0WykeWiuJ";
    public const string Oddech478 = "57E8Ajp3mbYxokJpIaVtv0";
    public const string RelaksacjaWieczorna = "2oWtZKk4FOd1qicROYSEI3";
    public const string Sypialnia1 = "6S6bAaG6dtF922BhSz6cFQ";
    public const string Sypialnia2 = "0ploGG5RVOQtKvxSPK6Iws";
    public const string DziennikSnuPdf = "75zRmz6h4w19gyycOQHL9R";
    public const string SenQuiz1 = "3id2LcOoG1ViorLJ4Yiby0";

    // Poprawne, proste identyfikatory do testów, którym nie zależy na wartości.
    public const string Id1 = "0000000000000000000001";
    public const string Id2 = "0000000000000000000002";
    public const string Id3 = "0000000000000000000003";
    public const string Id4 = "0000000000000000000004";

    // Różnią się tylko wielkością liter ostatniego znaku (wartości 10 i 36).
    public const string UpperA = "000000000000000000000A";
    public const string LowerA = "000000000000000000000a";
}
