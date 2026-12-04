using Materials.Domain.Library.Common;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Common;

public class ClientTimeTests
{
    [Fact]
    public void Client_time_is_converted_to_utc()
    {
        var utc = ClientTime.Clamp(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.FromHours(2)), T0.AddHours(1));

        utc.Should().Be(T0);
        utc.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void A_time_from_the_future_is_clamped_to_the_server_time()
        => ClientTime.Clamp(T0.AddDays(3), T0).Should().Be(T0);

    [Fact]
    public void A_time_in_the_past_has_no_lower_bound()
        => ClientTime.Clamp(T0.AddYears(-30), T0).Should().Be(T0.AddYears(-30));

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void The_latest_client_time_wins_and_an_equal_time_overrides(int storedOffsetMinutes, bool overrides)
        => LatestWins.Overrides(T0.AddMinutes(storedOffsetMinutes), T0).Should().Be(overrides);

    [Theory]
    [InlineData("user-1", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_user_id_is_non_empty_and_at_most_64_characters(string? value, bool wellFormed)
    {
        UserId.Create(value).IsSuccess.Should().Be(wellFormed);
        UserId.Create(new string('u', 64)).IsSuccess.Should().BeTrue();
        UserId.Create(new string('u', 65)).IsSuccess.Should().BeFalse();
    }
}
