using Materials.Catalog.Domain.Markup;

namespace Materials.Tests.Domain.Markup;

public class ExternalIdTests
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    // Największa wartość 2^128 − 1; policzona niezależnie (System.Numerics.BigInteger, skrypt poza repozytorium).
    private const string MaxId = "7n42DGM5Tflk9n8mt7Fhc7";

    // Pierwsza wartość ponad maksimum: 2^128.
    private const string FirstTooBig = "7n42DGM5Tflk9n8mt7Fhc8";

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "0000000000000000000000")]
    [InlineData("00000000-0000-0000-0000-000000000001", "0000000000000000000001")]
    [InlineData("00000000-0000-0000-0000-00000000003d", "000000000000000000000z")]
    [InlineData("00000000-0000-0000-0000-00000000003e", "0000000000000000000010")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff", MaxId)]
    public void Format_and_TryParse_round_trip(string guid, string base62)
    {
        ExternalId.Format(Guid.Parse(guid)).Should().Be(base62);
        ExternalId.TryParse(base62, out var parsed).Should().BeTrue();
        parsed.Should().Be(Guid.Parse(guid));
    }

    [Fact]
    public void Sample_ids_have_their_documented_base62_form()
    {
        ExternalId.Format(SampleIds.FazySnuGuid).Should().Be(SampleIds.FazySnu);
        ExternalId.Format(SampleIds.Oddech478Guid).Should().Be(SampleIds.Oddech478);
        ExternalId.Format(SampleIds.RelaksacjaWieczornaGuid).Should().Be(SampleIds.RelaksacjaWieczorna);
        ExternalId.Format(SampleIds.Sypialnia1Guid).Should().Be(SampleIds.Sypialnia1);
        ExternalId.Format(SampleIds.Sypialnia2Guid).Should().Be(SampleIds.Sypialnia2);
        ExternalId.Format(SampleIds.DziennikSnuPdfGuid).Should().Be(SampleIds.DziennikSnuPdf);
        ExternalId.Format(SampleIds.SenQuiz1Guid).Should().Be(SampleIds.SenQuiz1);
    }

    [Fact]
    public void Length_is_22()
    {
        ExternalId.Length.Should().Be(22);
    }

    [Fact]
    public void Random_guids_round_trip_with_22_characters_from_the_alphabet()
    {
        var random = new Random(20261130);
        var bytes = new byte[16];

        for (var i = 0; i < 1000; i++)
        {
            random.NextBytes(bytes);
            var id = new Guid(bytes);

            var text = ExternalId.Format(id);

            text.Should().HaveLength(22);
            text.Should().MatchRegex("^[0-9A-Za-z]{22}$");
            text.All(c => Alphabet.Contains(c)).Should().BeTrue();
            ExternalId.TryParse(text, out var parsed).Should().BeTrue(text);
            parsed.Should().Be(id);
        }
    }

    [Fact]
    public void Encoding_uses_big_endian_bytes_of_the_guid()
    {
        // Pierwszy bajt tekstowego zapisu GUID-a jest najstarszym bajtem liczby (2^120 i 255, policzone BigIntegerem).
        ExternalId.Format(Guid.Parse("01000000-0000-0000-0000-000000000000")).Should().Be("01szWVIyZES2MJoAMUmjwW");
        ExternalId.Format(Guid.Parse("00000000-0000-0000-0000-0000000000ff")).Should().Be("0000000000000000000047");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("000000000000000000000")]
    [InlineData("000000000000000000000-")]
    [InlineData("000000000000000000000ż")]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    [InlineData("00000000000000000000000")]
    [InlineData(" 000000000000000000000")]
    [InlineData(FirstTooBig)]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzz")]
    [InlineData("8000000000000000000000")]
    public void TryParse_rejects_invalid_text(string? text)
    {
        ExternalId.TryParse(text, out var id).Should().BeFalse();
        id.Should().Be(Guid.Empty);
    }

    [Fact]
    public void TryParse_is_case_sensitive()
    {
        ExternalId.TryParse(SampleIds.UpperA, out var upper).Should().BeTrue();
        ExternalId.TryParse(SampleIds.LowerA, out var lower).Should().BeTrue();

        upper.Should().NotBe(lower);
    }
}
