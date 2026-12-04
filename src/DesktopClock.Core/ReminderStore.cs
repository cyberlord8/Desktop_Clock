using System.Globalization;
using System.Text.Json;

namespace DesktopClock.Core;

public sealed record ReminderSchedule(Timer[] Timers, Alarm[] Alarms)
{
    public static ReminderSchedule Empty { get; } = new([], []);

    public ReminderSchedule WithSnoozedReminder(Guid id, DateTimeOffset now, TimeZoneInfo zone)
    {
        var until = now.AddMinutes(5);
        var timerIndex = Array.FindIndex(Timers, timer => timer.Id == id && timer.AlertAt <= now);
        if (timerIndex >= 0)
        {
            var timers = Timers.ToArray();
            timers[timerIndex] = timers[timerIndex] with { SnoozedUntil = until };
            return this with { Timers = timers };
        }

        var alarmIndex = Array.FindIndex(Alarms, alarm => alarm.Id == id && alarm.AlertAt(now, zone) <= now);
        if (alarmIndex >= 0)
        {
            var alarms = Alarms.ToArray();
            alarms[alarmIndex] = alarms[alarmIndex] with { SnoozedUntil = until };
            return this with { Alarms = alarms };
        }

        throw new FormatException("Only a due reminder can be snoozed.");
    }

    public string GetEditRequest(Guid id, TimeZoneInfo zone)
    {
        if (Timers.FirstOrDefault(timer => timer.Id == id) is { } timer)
        {
            var duration = timer.Duration;
            return duration switch
            {
                { Hours: 0, Minutes: 0, Seconds: 0 } => FormattableString.Invariant($"in {duration.TotalDays} days"),
                { Minutes: 0, Seconds: 0 } => FormattableString.Invariant($"in {duration.TotalHours} hours"),
                { Seconds: 0 } => FormattableString.Invariant($"in {duration.TotalMinutes} minutes"),
                _ => FormattableString.Invariant($"in {duration.TotalSeconds} seconds"),
            };
        }

        if (Alarms.FirstOrDefault(alarm => alarm.Id == id) is not { } alarm)
            throw new FormatException("That reminder is no longer scheduled.");

        if (alarm.RepeatText is null)
        {
            var local = TimeZoneInfo.ConvertTime(alarm.DueAt, zone);
            return local.ToString("yyyy-MM-dd 'at' HH:mm", CultureInfo.InvariantCulture);
        }

        var repeat = (Alarm.OrdinalName(alarm.WeekOfMonth), alarm.RepeatWeekday) switch
        {
            ({ } ordinal, { } weekday) => $"every {ordinal} {weekday}",
            (_, { } weekday) => $"every {weekday}",
            _ => "every day",
        };
        return $"{repeat} at {alarm.DueAt.ToString("HH:mm", CultureInfo.InvariantCulture)}";
    }

    public ReminderSchedule WithDraft(ReminderDraft draft, DateTimeOffset now, Guid? existingId = null)
    {
        var id = existingId ?? Guid.NewGuid();
        if (existingId is not null && !Timers.Any(timer => timer.Id == id) && !Alarms.Any(alarm => alarm.Id == id))
            throw new FormatException("That reminder is no longer scheduled.");

        return draft switch
        {
            TimerDraft timer when existingId is null =>
                this with { Timers = [.. Timers, new(id, timer.Description, now, timer.Duration)] },
            TimerDraft timer when Timers.Any(item => item.Id == id) =>
                this with { Timers = Timers.Select(item => item.Id == id ? item with { StartedAt = now, Duration = timer.Duration, SnoozedUntil = null } : item).ToArray() },
            AlarmDraft alarm when alarm.DueAt <= now =>
                throw new FormatException("That time has passed. Update the request and preview it again."),
            AlarmDraft alarm when existingId is null =>
                this with { Alarms = [.. Alarms, new(id, alarm.Description, alarm.DueAt, alarm.RepeatsDaily, alarm.RepeatWeekday, alarm.WeekOfMonth)] },
            AlarmDraft alarm when Alarms.Any(item => item.Id == id) =>
                this with { Alarms = Alarms.Select(item => item.Id == id
                    ? new Alarm(id, item.Description, alarm.DueAt, alarm.RepeatsDaily, alarm.RepeatWeekday, alarm.WeekOfMonth)
                    : item).ToArray() },
            _ => throw new FormatException("Enter a duration for a timer or a date, time, and optional repeat rule for an alarm."),
        };
    }
}

public sealed class ReminderStore(string path)
{
    public ReminderSchedule Load()
    {
        try
        {
            var schedule = JsonSerializer.Deserialize<ReminderSchedule>(File.ReadAllText(path));
            if (schedule?.Timers is null || schedule.Alarms is null)
                throw new JsonException("The reminder file must contain timer and alarm lists.");

            return schedule;
        }
        catch (FileNotFoundException)
        {
            return ReminderSchedule.Empty;
        }
        catch (DirectoryNotFoundException)
        {
            return ReminderSchedule.Empty;
        }
    }

    public void Save(ReminderSchedule schedule)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(schedule));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
