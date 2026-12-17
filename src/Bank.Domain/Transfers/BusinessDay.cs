namespace Bank.Domain.Transfers;

/// <summary>
/// The business day used for daily limits: a calendar day in the bank's time zone
/// (Asia/Jerusalem, D8), expressed as a UTC range for database queries.
/// A day can be 23 or 25 hours long when daylight saving time changes.
/// </summary>
public static class BusinessDay
{
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) RangeContaining(
        DateTimeOffset instant,
        TimeZoneInfo zone)
    {
        var localDate = TimeZoneInfo.ConvertTime(instant, zone).Date;
        return (LocalMidnightToUtc(localDate, zone), LocalMidnightToUtc(localDate.AddDays(1), zone));
    }

    private static DateTimeOffset LocalMidnightToUtc(DateTime localMidnight, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(localMidnight, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            // Some zones skip midnight when DST starts; the day then begins an hour later.
            local = local.AddHours(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }
}
