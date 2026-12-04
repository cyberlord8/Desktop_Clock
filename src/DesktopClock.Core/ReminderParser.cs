using System.Globalization;
using System.Text.RegularExpressions;

namespace DesktopClock.Core;

public sealed class ReminderParser : IReminderParser
{
    private const string AlarmDate = @"(?<date>today|tomorrow|[0-9]{4}-[0-9]{2}-[0-9]{2})";
    private const string AlarmTime = @"(?<time>[0-9]{1,2}(?::[0-9]{2})?\s*[ap]m|[0-9]{2}:[0-9]{2})";
    private const string Daily = @"(?<daily>every\s*day|daily)";
    private const string Repeat = Daily + @"|every (?:(?<ordinal>first|second|third|fourth|fifth) )?(?<weekday>Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday)";

    public ReminderDraft Parse(string request, DateTimeOffset now, TimeZoneInfo zone)
    {
        var input = request.Trim().TrimEnd('.', '!', '?');
        var timer = Regex.Match(input,
            @"^(?:(?:remind me|set (?:a )?timer) )?(?:in |for )?(?<quantity>[0-9]+) (?<unit>seconds?|minutes?|hours?|days?)(?: to (?<description>.+))?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (timer.Success)
        {
            if (!int.TryParse(timer.Groups["quantity"].Value, out var quantity) || quantity is < 1 or > 36500)
                throw new FormatException("Enter a duration with a number from 1 to 36,500.");

            var duration = timer.Groups["unit"].Value.ToLowerInvariant()[0] switch
            {
                's' => TimeSpan.FromSeconds(quantity),
                'm' => TimeSpan.FromMinutes(quantity),
                'h' => TimeSpan.FromHours(quantity),
                _ => TimeSpan.FromDays(quantity),
            };
            return new TimerDraft(Description(timer, "Timer"), duration);
        }

        var alarm = Regex.Match(input,
            $@"^(?:(?:set (?:an )?alarm(?: for)?|remind me) )?(?:(?:{AlarmDate}|{Repeat}) at |(?:at )?){AlarmTime}(?: (?:{Repeat}))?(?: to (?:remind me to )?(?<description>.+))?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (!alarm.Success)
        {
            alarm = Regex.Match(input,
                $@"^(?:remind me to )?(?<description>.+?)(?: (?:{AlarmDate}|{Repeat}))? at {AlarmTime}(?: (?:{Repeat}))?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        if (!alarm.Success || !TimeOnly.TryParseExact(
            alarm.Groups["time"].Value.Replace(" ", ""), ["htt", "h:mmtt", "HH:mm"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            throw new FormatException("Try “in 20 minutes to check the oven” or “tomorrow at 8 AM”. Use AM/PM or a 24-hour time such as 16:00.");
        }

        var daily = alarm.Groups["daily"];
        var weekday = alarm.Groups["weekday"];
        if (daily.Success || weekday.Success)
        {
            if (alarm.Groups["date"].Success || daily.Captures.Count + weekday.Captures.Count != 1)
                throw new FormatException("Use one repeat rule, such as “every day at 6 PM” or “every Wednesday at 8 PM”.");

            DayOfWeek? repeatWeekday = weekday.Success ? Enum.Parse<DayOfWeek>(weekday.Value, ignoreCase: true) : null;
            int? weekOfMonth = alarm.Groups["ordinal"].Value.ToLowerInvariant() switch
            {
                "first" => 1,
                "second" => 2,
                "third" => 3,
                "fourth" => 4,
                "fifth" => 5,
                _ => null,
            };
            var firstOccurrence = Alarm.NextOccurrence(time, now, zone, repeatWeekday, weekOfMonth);
            return new AlarmDraft(Description(alarm, "Alarm"), firstOccurrence, daily.Success, repeatWeekday, weekOfMonth);
        }

        var localNow = TimeZoneInfo.ConvertTime(now, zone);
        var day = DateOnly.FromDateTime(localNow.DateTime);
        var date = alarm.Groups["date"].Value.ToLowerInvariant();
        if (date == "tomorrow")
            day = day.AddDays(1);
        else if (date is not ("" or "today") &&
                 !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
            throw new FormatException("Enter a valid date in YYYY-MM-DD format.");

        var localTarget = day.ToDateTime(time);
        if (date == "" && localTarget <= localNow.DateTime)
            localTarget = localTarget.AddDays(1);

        if (zone.IsInvalidTime(localTarget) || zone.IsAmbiguousTime(localTarget))
            throw new FormatException("That local time is skipped or occurs twice because of a daylight-saving transition. Choose another time.");

        var dueAt = new DateTimeOffset(localTarget, zone.GetUtcOffset(localTarget));
        if (dueAt <= now)
            throw new FormatException("Choose an alarm time in the future.");

        return new AlarmDraft(Description(alarm, "Alarm"), dueAt);
    }

    private static string Description(Match match, string fallback) =>
        match.Groups["description"].Success ? match.Groups["description"].Value.Trim() : fallback;
}
