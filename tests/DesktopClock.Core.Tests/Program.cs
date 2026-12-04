using DesktopClock.Core;

var tests = new (string Name, Action Test)[]
{
    ("parses a natural-language timer", ParsesTimer),
    ("parses natural-language alarms", ParsesAlarms),
    ("repeats daily alarms at the same local time", RepeatsDailyAlarms),
    ("repeats alarms on weekly and monthly weekdays", RepeatsWeekdayAlarms),
    ("rejects incomplete and ambiguous reminders", RejectsInvalidReminders),
    ("keeps scheduled reminders and removals across reloads", RoundTripsReminders),
    ("updates a reminder in place and preserves its description", EditsReminders),
    ("snoozes due reminders without moving the repeat schedule", SnoozesReminders),
    ("formats a reading in the supplied time zone", FormatsReading),
    ("keeps the city and time-zone identity", PreservesIdentity),
    ("fails when the time-zone resolver cannot resolve a zone", FailsForUnknownZone),
    ("contains unique cities with valid time zones", ValidatesClockCatalog),
    ("round-trips settings through JSON", RoundTripsSettings),
    ("uses defaults when the settings file is missing", UsesDefaultsWhenMissing),
    ("uses defaults when the settings file is malformed", UsesDefaultsWhenMalformed),
};

var failures = 0;
foreach (var (name, test) in tests)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failures++;
        Console.WriteLine($"FAIL {name}: {error.Message}");
    }
}

return failures == 0 ? 0 : 1;

static void ParsesTimer()
{
    var parser = new ReminderParser();
    var now = DateTimeOffset.UnixEpoch;
    var expected = new TimerDraft("check the oven", TimeSpan.FromMinutes(20));
    AssertEqual<ReminderDraft>(expected, parser.Parse("Remind me in 20 minutes to check the oven.", now, TimeZoneInfo.Utc));
    AssertEqual<ReminderDraft>(expected with { Description = "Timer" }, parser.Parse("In 20 minutes", now, TimeZoneInfo.Utc));
}

static void ParsesAlarms()
{
    var parser = new ReminderParser();
    var noon = new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    AssertEqual<ReminderDraft>(new AlarmDraft("take my medications", noon.AddHours(6)),
        parser.Parse("Remind me to take my medications at 6pm", noon, TimeZoneInfo.Utc));
    AssertEqual<ReminderDraft>(new AlarmDraft("feed the dogs", noon.AddHours(18)),
        parser.Parse("Remind me to feed the dogs at 6 AM", noon, TimeZoneInfo.Utc));
    AssertEqual<ReminderDraft>(new AlarmDraft("meet at the park", noon.AddHours(28)),
        parser.Parse("Remind me to meet at the park tomorrow at 16:00.", noon, TimeZoneInfo.Utc));
    var now = new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero);
    var zone = TimeZoneInfo.CreateCustomTimeZone("Test +02", TimeSpan.FromHours(2), "Test +02", "Test +02");
    AssertEqual<ReminderDraft>(new AlarmDraft("feed the dogs", new DateTimeOffset(2026, 12, 4, 16, 0, 0, TimeSpan.FromHours(2))),
        parser.Parse("Set an alarm for 4 PM to remind me to feed the dogs.", now, zone));
    AssertEqual<ReminderDraft>(new AlarmDraft("Alarm", new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.FromHours(2))),
        parser.Parse("tomorrow at 8 AM", now, zone));
}

static void RepeatsDailyAlarms()
{
    var parser = new ReminderParser();
    var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    var first = new DateTimeOffset(2027, 3, 13, 18, 0, 0, TimeSpan.FromHours(-5));
    var second = new DateTimeOffset(2027, 3, 14, 18, 0, 0, TimeSpan.FromHours(-4));
    AssertEqual<ReminderDraft>(new AlarmDraft("take my medications", first, RepeatsDaily: true),
        parser.Parse("Remind me to take my medications everyday at 6pm", first.AddHours(-1), zone));
    AssertEqual<ReminderDraft>(new AlarmDraft("feed the dogs", second, RepeatsDaily: true),
        parser.Parse("Remind me to feed the dogs at 6 PM every day", first, zone));
    AssertEqual<ReminderDraft>(new AlarmDraft("Alarm", second, RepeatsDaily: true),
        parser.Parse("Set an alarm daily at 18:00", first, zone));
    AssertEqual(new DateTimeOffset(2027, 3, 15, 2, 30, 0, TimeSpan.FromHours(-4)),
        Alarm.NextDailyOccurrence(new TimeOnly(2, 30), first, zone));

    var alarm = new Alarm(Guid.NewGuid(), "Feed the dogs", first, RepeatsDaily: true);
    AssertEqual(first, alarm.CurrentOccurrence(second.AddMinutes(-1), zone));
    AssertEqual(second, alarm.CurrentOccurrence(second, zone));
    AssertEqual(second.AddDays(3), alarm.CurrentOccurrence(second.AddDays(3).AddMinutes(1), zone));
}

static void RepeatsWeekdayAlarms()
{
    var parser = new ReminderParser();
    var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    var now = new DateTimeOffset(2027, 3, 10, 12, 0, 0, TimeSpan.FromHours(-5));
    var wednesday = new DateTimeOffset(2027, 3, 10, 20, 0, 0, TimeSpan.FromHours(-5));
    var friday = new DateTimeOffset(2027, 3, 19, 3, 45, 0, TimeSpan.FromHours(-4));
    AssertEqual<ReminderDraft>(new AlarmDraft("Alarm", wednesday, RepeatWeekday: DayOfWeek.Wednesday),
        parser.Parse("Every Wednesday at 8pm", now, zone));
    AssertEqual<ReminderDraft>(new AlarmDraft("Alarm", friday, RepeatWeekday: DayOfWeek.Friday, WeekOfMonth: 3),
        parser.Parse("Every third Friday at 3:45AM", now, zone));
    var scrabble = (AlarmDraft)parser.Parse("Play scrabble every second wednesday at 4pm", now, zone);
    AssertEqual(new AlarmDraft("Play scrabble", wednesday.AddHours(-4), RepeatWeekday: DayOfWeek.Wednesday, WeekOfMonth: 2), scrabble);
    AssertEqual("Repeats on the second Wednesday of each month", scrabble.RepeatText);

    var weekly = new Alarm(Guid.NewGuid(), "Weekly", wednesday, RepeatWeekday: DayOfWeek.Wednesday);
    AssertEqual(new DateTimeOffset(2027, 3, 17, 20, 0, 0, TimeSpan.FromHours(-4)), weekly.NextOccurrence(wednesday, zone));
    var monthly = new Alarm(Guid.NewGuid(), "Monthly", friday, RepeatWeekday: DayOfWeek.Friday, WeekOfMonth: 3);
    var april = new DateTimeOffset(2027, 4, 16, 3, 45, 0, TimeSpan.FromHours(-4));
    AssertEqual(april, monthly.NextOccurrence(friday, zone));
    AssertEqual(april, monthly.CurrentOccurrence(april.AddDays(1), zone));
    WithTemporarySettingsPath(path =>
    {
        var store = new ReminderStore(path);
        store.Save(new([], [weekly, monthly]));
        AssertEqual(weekly, store.Load().Alarms[0]);
        AssertEqual(monthly, store.Load().Alarms[1]);
    });
}

static void RejectsInvalidReminders()
{
    var parser = new ReminderParser();
    var now = new DateTimeOffset(2026, 12, 3, 17, 0, 0, TimeSpan.Zero);
    AssertThrows<FormatException>(() => parser.Parse("at 4", now, TimeZoneInfo.Utc));
    AssertThrows<FormatException>(() => parser.Parse("today at 4 PM", now, TimeZoneInfo.Utc));
    AssertThrows<FormatException>(() => parser.Parse("in 0 minutes", now, TimeZoneInfo.Utc));

    var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    AssertThrows<FormatException>(() => parser.Parse("2027-03-14 at 2:30 AM", now, eastern));
    AssertThrows<FormatException>(() => parser.Parse("2027-11-07 at 1:30 AM", now, eastern));
}

static void RoundTripsReminders()
{
    WithTemporarySettingsPath(path =>
    {
        var now = DateTimeOffset.UnixEpoch;
        var timer = new DesktopClock.Core.Timer(Guid.NewGuid(), "Check the oven", now, TimeSpan.FromMinutes(20));
        var alarm = new Alarm(Guid.NewGuid(), "Feed the dogs", now.AddHours(16));
        File.WriteAllText(path, """{"Timers":[],"Alarms":[{"Id":"00000000-0000-0000-0000-000000000000","Description":"Legacy","DueAt":"2026-12-04T18:00:00+00:00"}]}""");
        AssertEqual(false, new ReminderStore(path).Load().Alarms.Single().RepeatsDaily);

        var daily = new Alarm(Guid.NewGuid(), "Daily", now.AddHours(18), RepeatsDaily: true);
        new ReminderStore(path).Save(new([timer], [alarm, daily]));

        var loaded = new ReminderStore(path).Load();
        AssertEqual(timer, loaded.Timers.Single());
        AssertEqual(now.AddMinutes(20), loaded.Timers.Single().DueAt);
        AssertEqual(alarm, loaded.Alarms[0]);
        AssertEqual(daily, loaded.Alarms[1]);

        new ReminderStore(path).Save(ReminderSchedule.Empty);
        loaded = new ReminderStore(path).Load();
        AssertEqual(0, loaded.Timers.Length);
        AssertEqual(0, loaded.Alarms.Length);
    });
}

static void EditsReminders()
{
    var now = new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    var alarm = new Alarm(Guid.NewGuid(), "Scrabble Night", now.AddHours(6), RepeatsDaily: true);
    var timer = new DesktopClock.Core.Timer(Guid.NewGuid(), "Check the oven", now, TimeSpan.FromMinutes(20));
    var schedule = new ReminderSchedule([timer], [alarm]);
    var parser = new ReminderParser();
    AssertEqual("every day at 18:00", schedule.GetEditRequest(alarm.Id, TimeZoneInfo.Utc));
    AssertEqual("in 20 minutes", schedule.GetEditRequest(timer.Id, TimeZoneInfo.Utc));

    var monthly = parser.Parse("every second Tuesday at 4pm", now, TimeZoneInfo.Utc);
    var updated = schedule.WithDraft(monthly, now, alarm.Id);
    var expected = new Alarm(alarm.Id, alarm.Description, new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero),
        RepeatWeekday: DayOfWeek.Tuesday, WeekOfMonth: 2);
    AssertEqual(expected, updated.Alarms.Single());
    AssertEqual("every second Tuesday at 16:00", updated.GetEditRequest(alarm.Id, TimeZoneInfo.Utc));
    AssertEqual(timer, updated.Timers.Single());
    AssertEqual(alarm, schedule.Alarms.Single());

    var oneShot = updated.WithDraft(parser.Parse("2026-12-09 at 17:00", now, TimeZoneInfo.Utc), now, alarm.Id);
    AssertEqual("2026-12-09 at 17:00", oneShot.GetEditRequest(alarm.Id, TimeZoneInfo.Utc));
    AssertEqual<string?>(null, oneShot.Alarms.Single().RepeatText);
    var newStart = now.AddMinutes(1);
    var restarted = updated.WithDraft(parser.Parse("in 10 minutes", now, TimeZoneInfo.Utc), newStart, timer.Id);
    AssertEqual(timer with { StartedAt = newStart, Duration = TimeSpan.FromMinutes(10) }, restarted.Timers.Single());
    AssertThrows<FormatException>(() => schedule.WithDraft(monthly, now, Guid.NewGuid()));
    AssertThrows<FormatException>(() => schedule.WithDraft(monthly, now.AddDays(7), alarm.Id));
    WithTemporarySettingsPath(path =>
    {
        var store = new ReminderStore(path);
        store.Save(updated);
        AssertEqual(expected, store.Load().Alarms.Single());
    });
}

static void SnoozesReminders()
{
    var due = new DateTimeOffset(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);
    var timer = new DesktopClock.Core.Timer(Guid.NewGuid(), "Timer", due.AddMinutes(-20), TimeSpan.FromMinutes(20));
    var alarm = new Alarm(Guid.NewGuid(), "Daily", due, RepeatsDaily: true);
    var schedule = new ReminderSchedule([timer], [alarm]);
    AssertThrows<FormatException>(() => schedule.WithSnoozedReminder(alarm.Id, due.AddSeconds(-1), TimeZoneInfo.Utc));

    var snoozed = schedule.WithSnoozedReminder(alarm.Id, due, TimeZoneInfo.Utc)
        .WithSnoozedReminder(timer.Id, due, TimeZoneInfo.Utc);
    var wake = due.AddMinutes(5);
    AssertEqual(wake, snoozed.Timers.Single().AlertAt);
    AssertEqual(wake, snoozed.Alarms.Single().AlertAt(due, TimeZoneInfo.Utc));
    AssertEqual(due.AddDays(1), snoozed.Alarms.Single().NextOccurrence(wake, TimeZoneInfo.Utc));
    AssertEqual(due.AddDays(1), snoozed.Alarms.Single().AlertAt(due.AddDays(1), TimeZoneInfo.Utc));
    AssertThrows<FormatException>(() => snoozed.WithSnoozedReminder(alarm.Id, due.AddMinutes(1), TimeZoneInfo.Utc));
    AssertEqual(wake.AddMinutes(5), snoozed.WithSnoozedReminder(alarm.Id, wake, TimeZoneInfo.Utc)
        .Alarms.Single().AlertAt(wake, TimeZoneInfo.Utc));

    WithTemporarySettingsPath(path =>
    {
        var store = new ReminderStore(path);
        store.Save(snoozed);
        AssertEqual(wake, store.Load().Timers.Single().AlertAt);
        AssertEqual(wake, store.Load().Alarms.Single().AlertAt(wake, TimeZoneInfo.Utc));
    });
}

static void FormatsReading()
{
    var zone = TimeZoneInfo.CreateCustomTimeZone("Test +02", TimeSpan.FromHours(2), "Test +02", "Test +02");
    var service = new ClockTimeService(_ => zone);
    var clock = new ClockDefinition("test", "Test City", zone.Id);
    var instant = new DateTimeOffset(2026, 10, 16, 12, 34, 56, TimeSpan.Zero);

    var reading = service.GetReading(clock, instant);

    AssertEqual("14:34:56", reading.TimeText);
    AssertEqual("Fri, Oct 16", reading.DateText);
}

static void PreservesIdentity()
{
    var zone = TimeZoneInfo.Utc;
    var service = new ClockTimeService(_ => zone);
    var clock = new ClockDefinition("utc", "UTC", "UTC");

    var reading = service.GetReading(clock, DateTimeOffset.UnixEpoch);

    AssertEqual("UTC", reading.City);
    AssertEqual("UTC", reading.TimeZoneId);
}

static void FailsForUnknownZone()
{
    var service = new ClockTimeService(_ => throw new TimeZoneNotFoundException("missing"));
    var clock = new ClockDefinition("missing", "Missing", "missing");

    AssertThrows<TimeZoneNotFoundException>(() => service.GetReading(clock, DateTimeOffset.UtcNow));
}

static void ValidatesClockCatalog()
{
    AssertEqual(ClockCatalog.Default.Count, ClockCatalog.Default.Select(clock => clock.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

    foreach (var clock in ClockCatalog.Default)
    {
        _ = TimeZoneInfo.FindSystemTimeZoneById(clock.TimeZoneId);
    }
}

static void RoundTripsSettings()
{
    WithTemporarySettingsPath(path =>
    {
        var store = new JsonClockSettingsStore(path);
        var expected = new ClockSettings(false, false, 128.5, 642.25, ["phoenix", "tokyo"], ClockLayout.Horizontal);

        store.Save(expected);

        var actual = store.Load();
        AssertEqual(expected.ShowDate, actual.ShowDate);
        AssertEqual(expected.AlwaysOnTop, actual.AlwaysOnTop);
        AssertEqual(expected.Layout, actual.Layout);
        AssertEqual(expected.Left, actual.Left);
        AssertEqual(expected.Top, actual.Top);
        AssertSequenceEqual(expected.ClockIds, actual.ClockIds);
    });
}

static void UsesDefaultsWhenMissing()
{
    WithTemporarySettingsPath(path =>
    {
        var settings = new JsonClockSettingsStore(path).Load();

        AssertEqual(ClockSettings.Default.ShowDate, settings.ShowDate);
        AssertEqual(ClockSettings.Default.AlwaysOnTop, settings.AlwaysOnTop);
        AssertSequenceEqual(ClockSettings.Default.ClockIds, settings.ClockIds);
    });
}

static void UsesDefaultsWhenMalformed()
{
    WithTemporarySettingsPath(path =>
    {
        File.WriteAllText(path, "{ this is not valid JSON }");

        var settings = new JsonClockSettingsStore(path).Load();

        AssertEqual(ClockSettings.Default.ShowDate, settings.ShowDate);
        AssertEqual(ClockSettings.Default.AlwaysOnTop, settings.AlwaysOnTop);
        AssertSequenceEqual(ClockSettings.Default.ClockIds, settings.ClockIds);
    });
}

static void WithTemporarySettingsPath(Action<string> test)
{
    var directory = Path.Combine(Environment.CurrentDirectory, ".test-data");
    Directory.CreateDirectory(directory);
    var path = Path.Combine(directory, $"desktop-clock-settings-{Guid.NewGuid():N}.json");
    try
    {
        test(path);
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
        if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
    }
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
    }
}

static void AssertSequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual)
{
    if (!expected.SequenceEqual(actual))
    {
        throw new InvalidOperationException($"Expected '{string.Join(", ", expected)}', got '{string.Join(", ", actual)}'.");
    }
}

static void AssertThrows<TException>(Action action) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}
