using System.Text;
using Materials.Application.Paging;

namespace Materials.IntegrationTests.Paging;

public class CursorTests
{
    [Theory]
    [InlineData("2026-11-30T10:00:00.1234567+00:00")]
    [InlineData("")]
    [InlineData("sen/pl ż \"cudzysłów\"")]
    public void Encode_and_decode_round_trip(string key)
    {
        var id = Guid.CreateVersion7();

        var cursor = Cursor.Encode(key, id);

        cursor.Should().MatchRegex("^[A-Za-z0-9_-]+$", "kursor to base64url bez dopełnienia");
        Cursor.TryDecode(cursor, out var decodedKey, out var decodedId).Should().BeTrue();
        (decodedKey, decodedId).Should().Be((key, id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nie kursor!")]
    [InlineData("eyJ4IjoxfQ")] // {"x":1} — brak k
    public void Undecodable_cursors_are_rejected(string? cursor)
        => Cursor.TryDecode(cursor, out _, out _).Should().BeFalse();

    [Fact]
    public void A_cursor_with_a_malformed_id_is_rejected()
    {
        var cursor = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"k\":\"a\",\"id\":\"nie-guid\"}")).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        Cursor.TryDecode(cursor, out _, out _).Should().BeFalse();
    }
}
