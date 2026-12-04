namespace DesktopClock.Core;

public sealed record Timer(Guid Id, string Description, DateTimeOffset StartedAt, TimeSpan Duration, DateTimeOffset? SnoozedUntil = null)
{
    public DateTimeOffset DueAt => StartedAt + Duration;

    [System.Text.Json.Serialization.JsonIgnore]
    public DateTimeOffset AlertAt => SnoozedUntil ?? DueAt;
}

public sealed record Alarm(Guid Id, string Description, DateTimeOffset DueAt, bool RepeatsDaily = false, DayOfWeek? RepeatWeekday = null, int? WeekOfMonth = null, DateTimeOffset? SnoozedUntil = null)
{
    public DateTimeOffset AlertAt(DateTimeOffset now, TimeZoneInfo zone)
    {
        var occurrence = CurrentOccurrence(now, zone);
        return SnoozedUntil is { } until && until > occurrence ? until : occurrence;
    }

    public DateTimeOffset NextOccurrence(DateTimeOffset now, TimeZoneInfo zone) =>
        NextOccurrence(TimeOnly.FromDateTime(DueAt.DateTime), now, zone, RepeatWeekday, WeekOfMonth);

    [System.Text.Json.Serialization.JsonIgnore]
    public string? RepeatText => DescribeRepeat(RepeatsDaily, RepeatWeekday, WeekOfMonth);

    internal static string? DescribeRepeat(bool daily, DayOfWeek? weekday, int? weekOfMonth) =>
        OrdinalName(weekOfMonth) switch
        {
            { } ordinal => $"Repeats on the {ordinal} {weekday} of each month",
            _ when weekday is not null => $"Repeats every {weekday}",
            _ when daily => "Repeats daily",
            _ => null,
        };

    internal static string? OrdinalName(int? weekOfMonth) =>
        weekOfMonth switch
        {
            1 => "first",
            2 => "second",
            3 => "third",
            4 => "fourth",
            5 => "fifth",
            _ => null,
        };

    public DateTimeOffset CurrentOccurrence(DateTimeOffset now, TimeZoneInfo zone)
    {
        if ((!RepeatsDaily && RepeatWeekday is null) || DueAt > now) return DueAt;

        var time = TimeOnly.FromDateTime(DueAt.DateTime);
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var firstDay = DateOnly.FromDateTime(DueAt.DateTime);
        for (; day > firstDay; day = day.AddDays(-1))
        {
            if (!MatchesDay(day, RepeatWeekday, WeekOfMonth)) continue;
            if (OccurrenceOn(day, time, zone) is { } occurrence && occurrence >= DueAt && occurrence <= now)
                return occurrence;
        }

        return DueAt;
    }

    public static DateTimeOffset NextDailyOccurrence(TimeOnly time, DateTimeOffset now, TimeZoneInfo zone) =>
        NextOccurrence(time, now, zone, null);

    internal static DateTimeOffset NextOccurrence(TimeOnly time, DateTimeOffset now, TimeZoneInfo zone, DayOfWeek? weekday, int? weekOfMonth = null)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        for (;; day = day.AddDays(1))
        {
            if (!MatchesDay(day, weekday, weekOfMonth)) continue;
            if (OccurrenceOn(day, time, zone) is { } occurrence && occurrence > now)
                return occurrence;
        }
    }

    private static bool MatchesDay(DateOnly day, DayOfWeek? weekday, int? weekOfMonth) =>
        (weekday is null || day.DayOfWeek == weekday) &&
        (weekOfMonth is null || (day.Day - 1) / 7 + 1 == weekOfMonth);

    private static DateTimeOffset? OccurrenceOn(DateOnly day, TimeOnly time, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(time);
        if (zone.IsInvalidTime(local)) return null;

        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}

public abstract record ReminderDraft(string Description);
public sealed record TimerDraft(string Description, TimeSpan Duration) : ReminderDraft(Description);
public sealed record AlarmDraft(string Description, DateTimeOffset DueAt, bool RepeatsDaily = false, DayOfWeek? RepeatWeekday = null, int? WeekOfMonth = null) : ReminderDraft(Description)
{
    public string? RepeatText => Alarm.DescribeRepeat(RepeatsDaily, RepeatWeekday, WeekOfMonth);
}

public interface IReminderParser
{
    ReminderDraft Parse(string request, DateTimeOffset now, TimeZoneInfo zone);
}
