using System.Text;
using Materials.Application.Paging;

namespace Materials.IntegrationTests.Paging;

public class CursorTests
{
    private sealed record TextKey(string Code, Guid Id);

    private sealed record TimeKey(DateTimeOffset At, Guid Id);

    private sealed record DayKey(DateOnly Day, Guid Id);

    [Theory]
    [InlineData("")]
    [InlineData("sen/pl ż \"cudzysłów\"")]
    public void A_key_round_trips(string code)
    {
        var key = new TextKey(code, Guid.CreateVersion7());

        var cursor = Cursor.Encode(key);

        cursor.Should().MatchRegex("^[A-Za-z0-9_-]+$", "kursor to base64url bez dopełnienia");
        Cursor.TryDecode<TextKey>(cursor, out var decoded).Should().BeTrue();
        decoded.Should().Be(key);
    }

    [Fact]
    public void Times_and_dates_keep_their_full_precision()
    {
        var time = new TimeKey(DateTimeOffset.Parse("2026-11-30T10:00:00.1234567+00:00", System.Globalization.CultureInfo.InvariantCulture), Guid.CreateVersion7());
        var day = new DayKey(new DateOnly(2026, 11, 30), Guid.CreateVersion7());

        Cursor.TryDecode<TimeKey>(Cursor.Encode(time), out var decodedTime).Should().BeTrue();
        Cursor.TryDecode<DayKey>(Cursor.Encode(day), out var decodedDay).Should().BeTrue();

        decodedTime.Should().Be(time);
        decodedDay.Should().Be(day);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nie kursor!")]
    [InlineData("eyJ4IjoxfQ")] // {"x":1}
    [InlineData("bnVsbA")] // null
    public void Undecodable_cursors_are_rejected(string cursor)
        => Cursor.TryDecode<TextKey>(cursor, out _).Should().BeFalse();

    [Theory]
    [InlineData("{\"Code\":\"a\",\"Id\":\"nie-guid\"}")]
    [InlineData("{\"Code\":null,\"Id\":\"0193d0a4-6d5c-7000-8000-000000000001\"}")]
    [InlineData("{\"Code\":\"a\"}")]
    [InlineData("{\"k\":\"a\",\"id\":\"0193d0a4-6d5c-7000-8000-000000000001\"}")]
    public void A_cursor_that_does_not_fill_the_key_is_rejected(string json)
    {
        var cursor = Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        Cursor.TryDecode<TextKey>(cursor, out _).Should().BeFalse();
    }

    [Fact]
    public void A_key_of_another_list_is_rejected()
    {
        var cursor = Cursor.Encode(new TimeKey(DateTimeOffset.UnixEpoch, Guid.CreateVersion7()));

        Cursor.TryDecode<TextKey>(cursor, out _).Should().BeFalse();
        Cursor.TryDecode<DayKey>(cursor, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, 20)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    public void A_limit_within_bounds_is_taken_and_a_missing_one_is_the_default(int? limit, int expected)
        => PageRequest<TextKey>.Create(limit, null).Ok().Limit.Should().Be(expected);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public void A_limit_out_of_bounds_is_refused_not_clamped(int limit)
        => PageRequest<TextKey>.Create(limit, null).Failure!.Code.Should().Be("invalid_parameter");

    [Fact]
    public void The_next_cursor_is_the_key_of_the_last_row_shown_and_only_when_more_rows_exist()
    {
        var page = PageRequest<TextKey>.Create(2, null).Ok();
        var id = Guid.CreateVersion7();

        page.NextCursor(["a", "b"], code => new TextKey(code, id)).Should().BeNull();
        var next = page.NextCursor(["a", "b", "c"], code => new TextKey(code, id));

        PageRequest<TextKey>.Create(2, next).Ok().After.Should().Be(new TextKey("b", id));
        PageRequest<TextKey>.Create(2, "zly").Failure!.Code.Should().Be("invalid_cursor");
    }
}
