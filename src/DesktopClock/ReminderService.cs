using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using DesktopClock.Core;
using Forms = System.Windows.Forms;

namespace DesktopClock;

internal sealed record ReminderEntry(Guid Id, string Title, DateTimeOffset DueAt, bool IsDue, bool Repeats = false, bool IsSnoozed = false)
{
    public string Details => $"{(IsDue ? "Due · " : IsSnoozed ? "Snoozed until " : "")}{DueAt.ToLocalTime():f}";
}

internal sealed class ReminderService : IDisposable
{
    private readonly ReminderStore _store;
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Dictionary<Guid, DateTimeOffset> _announced = [];
    private readonly MainWindow _clock;
    private ReminderSchedule _schedule = ReminderSchedule.Empty;
    private Exception? _loadError;
    private RemindersWindow? _window;
    private Forms.NotifyIcon? _tray;
    private FileStream? _storageLock;

    public ReminderService(MainWindow clock)
    {
        _clock = clock;
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopClock");
        _store = new ReminderStore(Path.Combine(directory, "reminders.json"));

        try
        {
            Directory.CreateDirectory(directory);
            _storageLock = File.Open(Path.Combine(directory, "reminders.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            _schedule = _store.Load();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            _loadError = error;
        }

        _poll.Tick += (_, _) => DeliverDue();
        _poll.Start();
    }

    public bool HasReminders => _schedule.Timers.Length + _schedule.Alarms.Length > 0;

    public IEnumerable<ReminderEntry> GetEntries()
    {
        var now = DateTimeOffset.UtcNow;
        return _schedule.Timers.Select(timer => new ReminderEntry(timer.Id, $"Timer · {timer.Description}", timer.AlertAt,
                timer.AlertAt <= now, IsSnoozed: timer.SnoozedUntil > now))
            .Concat(_schedule.Alarms.Select(alarm =>
            {
                var dueAt = alarm.AlertAt(now, TimeZoneInfo.Local);
                var repeat = alarm.RepeatText;
                var title = repeat is null ? $"Alarm · {alarm.Description}" : $"Alarm · {alarm.Description} · {repeat}";
                return new ReminderEntry(alarm.Id, title, dueAt, dueAt <= now, repeat is not null, alarm.SnoozedUntil > now);
            }))
            .OrderBy(entry => entry.DueAt);
    }

    public string GetEditRequest(Guid id) => _schedule.GetEditRequest(id, TimeZoneInfo.Local);

    public void Schedule(ReminderDraft draft, DateTimeOffset now, Guid? existingId = null)
    {
        Save(_schedule.WithDraft(draft, now, existingId));
        if (existingId is { } id)
            _announced.Remove(id);
    }

    public void Remove(Guid id)
    {
        Save(new(_schedule.Timers.Where(timer => timer.Id != id).ToArray(),
                 _schedule.Alarms.Where(alarm => alarm.Id != id).ToArray()));
        _announced.Remove(id);
    }

    public void Snooze(Guid id, DateTimeOffset now)
    {
        Save(_schedule.WithSnoozedReminder(id, now, TimeZoneInfo.Local));
        _announced.Remove(id);
    }

    public void Dismiss(ReminderEntry entry, DateTimeOffset now)
    {
        if (!entry.Repeats)
        {
            Remove(entry.Id);
            return;
        }

        Save(_schedule with
        {
            Alarms = _schedule.Alarms.Select(alarm => alarm.Id == entry.Id
                ? alarm with { DueAt = alarm.NextOccurrence(now, TimeZoneInfo.Local), SnoozedUntil = null }
                : alarm).ToArray(),
        });
        _announced.Remove(entry.Id);
    }

    private void Save(ReminderSchedule schedule)
    {
        if (_loadError is not null)
            throw new IOException("Reminder storage is unavailable. Restart Desktop Clock after resolving the storage error.", _loadError);

        _store.Save(schedule);
        _schedule = schedule;
        _window?.Refresh();
    }

    public void ShowWindow()
    {
        if (_loadError is not null)
        {
            MessageBox.Show($"Could not open reminder storage. {_loadError.Message}", "Desktop Clock", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_window is null)
        {
            _window = new RemindersWindow(this);
            _window.Closed += (_, _) => _window = null;
        }

        _window.Refresh();
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void DeliverDue()
    {
        var newlyDue = GetEntries().Where(entry => entry.IsDue && _announced.GetValueOrDefault(entry.Id) != entry.DueAt).ToArray();
        if (newlyDue.Length == 0) return;

        foreach (var entry in newlyDue)
            _announced[entry.Id] = entry.DueAt;

        System.Media.SystemSounds.Exclamation.Play();
        ShowWindow();
        if (_window is null) return;
        _window.SelectDueReminder(newlyDue[0].Id);
        _window.Topmost = true;
        _window.Topmost = false;
    }

    public void HideClock()
    {
        if (_tray is null)
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Show clock", null, (_, _) => ShowClock());
            menu.Items.Add("Timers and alarms", null, (_, _) => ShowWindow());
            menu.Items.Add("Exit Desktop Clock", null, (_, _) => _clock.Exit());
            using var stream = Application.GetResourceStream(new Uri("DesktopClock.ico", UriKind.Relative)).Stream;
            var iconSize = Forms.SystemInformation.SmallIconSize;
            using var icon = new System.Drawing.Icon(stream, iconSize.Width, iconSize.Height);
            _tray = new Forms.NotifyIcon
            {
                Text = "Desktop Clock",
                Icon = (System.Drawing.Icon)icon.Clone(),
                ContextMenuStrip = menu,
            };
            _tray.DoubleClick += (_, _) => ShowClock();
        }
        _tray.Visible = true;
        _clock.Hide();
    }

    private void ShowClock()
    {
        _clock.Show();
        _clock.WindowState = WindowState.Normal;
        _clock.Activate();
        if (_tray is not null) _tray.Visible = false;
    }

    public void Dispose()
    {
        _poll.Stop();
        var trayIcon = _tray?.Icon;
        _tray?.ContextMenuStrip?.Dispose();
        _tray?.Dispose();
        trayIcon?.Dispose();
        _storageLock?.Dispose();
    }
}
