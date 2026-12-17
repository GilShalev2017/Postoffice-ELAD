using Bank.Domain.Transfers;

namespace Bank.UnitTests.Domain;

public class BusinessDayTests
{
    private static readonly TimeZoneInfo Israel = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");

    private static DateTimeOffset Utc(int y, int mo, int d, int h, int mi = 0, int s = 0) =>
        new(y, mo, d, h, mi, s, TimeSpan.Zero);

    [Fact]
    public void Winter_day_runs_from_local_midnight_to_local_midnight()
    {
        var (start, end) = BusinessDay.RangeContaining(Utc(2026, 12, 17, 10), Israel);

        Assert.Equal(Utc(2026, 12, 16, 22), start); // 00:00 at UTC+2
        Assert.Equal(Utc(2026, 12, 17, 22), end);
    }

    [Fact]
    public void Seconds_either_side_of_local_midnight_fall_in_different_days() // E7
    {
        var (beforeStart, _) = BusinessDay.RangeContaining(Utc(2026, 12, 17, 21, 59, 59), Israel); // 23:59:59 local
        var (afterStart, _) = BusinessDay.RangeContaining(Utc(2026, 12, 17, 22, 0, 1), Israel);    // 00:00:01 local

        Assert.Equal(Utc(2026, 12, 16, 22), beforeStart);
        Assert.Equal(Utc(2026, 12, 17, 22), afterStart);
    }

    [Fact]
    public void Day_when_summer_time_starts_is_23_hours() // 27 Mar 2026
    {
        var (start, end) = BusinessDay.RangeContaining(Utc(2026, 3, 27, 10), Israel);

        Assert.Equal(TimeSpan.FromHours(23), end - start);
    }

    [Fact]
    public void Day_when_summer_time_ends_is_25_hours() // 25 Oct 2026
    {
        var (start, end) = BusinessDay.RangeContaining(Utc(2026, 10, 25, 10), Israel);

        Assert.Equal(TimeSpan.FromHours(25), end - start);
    }
}
