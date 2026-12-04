using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DesktopClock.Core;

namespace DesktopClock;

public partial class RemindersWindow : Window
{
    private readonly ReminderService _service;
    private readonly IReminderParser _parser = new ReminderParser();
    private ReminderDraft? _draft;
    private Guid? _editingId;

    internal RemindersWindow(ReminderService service)
    {
        _service = service;
        InitializeComponent();
        Refresh();
    }

    internal void Refresh()
    {
        var selected = (Reminders.SelectedItem as ReminderEntry)?.Id;
        var entries = _service.GetEntries().ToArray();
        Reminders.ItemsSource = entries;
        Reminders.SelectedItem = entries.FirstOrDefault(entry => entry.Id == selected);
    }

    internal void SelectDueReminder(Guid id)
    {
        if (Reminders.SelectedItem is ReminderEntry { IsDue: true }) return;
        Reminders.SelectedItem = Reminders.Items.OfType<ReminderEntry>().FirstOrDefault(entry => entry.Id == id);
    }

    private void RequestChanged(object sender, TextChangedEventArgs e)
    {
        _draft = null;
        Confirm.IsEnabled = false;
        Status.Text = "";
    }

    private void PreviewClicked(object sender, RoutedEventArgs e)
    {
        _draft = null;
        Confirm.IsEnabled = false;
        try
        {
            _draft = _parser.Parse(Request.Text, DateTimeOffset.Now, TimeZoneInfo.Local);
            var description = _editingId is null ? $" · {_draft.Description}" : "";
            Status.Text = _draft switch
            {
                TimerDraft timer => $"Timer{description} · {timer.Duration:g} from confirmation",
                AlarmDraft { RepeatText: { } repeat } alarm => $"Alarm{description} · {repeat} · First alarm {alarm.DueAt.ToLocalTime():f}",
                AlarmDraft alarm => $"Alarm{description} · {alarm.DueAt.ToLocalTime():f}",
                _ => throw new InvalidOperationException(),
            };
            Confirm.IsEnabled = true;
        }
        catch (FormatException error)
        {
            Status.Text = error.Message;
        }
    }

    private void ConfirmClicked(object sender, RoutedEventArgs e)
    {
        if (_draft is null) return;
        try
        {
            var editing = _editingId is not null;
            _service.Schedule(_draft, DateTimeOffset.Now, _editingId);
            ClearEditor();
            Status.Text = editing ? "Reminder updated." : "Reminder scheduled.";
        }
        catch (FormatException error)
        {
            Status.Text = error.Message;
            _draft = null;
            Confirm.IsEnabled = false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Could not save the reminder. {error.Message}";
        }
    }

    private void EditClicked(object sender, RoutedEventArgs e)
    {
        if (Reminders.SelectedItem is not ReminderEntry entry) return;
        try
        {
            var request = _service.GetEditRequest(entry.Id);
            _editingId = entry.Id;
            EditingReminder.Text = $"Editing {entry.Title}. Change the time or repeat rule, then preview.";
            EditingReminder.Visibility = Visibility.Visible;
            Confirm.Content = "Save changes";
            CancelEdit.Visibility = Visibility.Visible;
            Request.Text = request;
            _draft = null;
            Confirm.IsEnabled = false;
            Status.Text = "";
            Request.Focus();
            Request.SelectAll();
        }
        catch (FormatException error)
        {
            Status.Text = error.Message;
        }
    }

    private void CancelEditClicked(object sender, RoutedEventArgs e) => ClearEditor();

    private void ClearEditor()
    {
        _editingId = null;
        _draft = null;
        EditingReminder.Visibility = Visibility.Collapsed;
        CancelEdit.Visibility = Visibility.Collapsed;
        Confirm.Content = "Confirm and schedule";
        Confirm.IsEnabled = false;
        Request.Clear();
        Status.Text = "";
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var entry = Reminders.SelectedItem as ReminderEntry;
        Edit.IsEnabled = entry is not null;
        Snooze.Visibility = entry?.IsDue == true ? Visibility.Visible : Visibility.Collapsed;
        Remove.IsEnabled = entry is not null;
        Remove.Content = entry?.IsDue == true ? "Dismiss reminder"
            : entry?.Repeats == true ? "Cancel repeating alarm" : "Cancel reminder";
        CancelRepeat.Visibility = entry is { Repeats: true, IsDue: true } ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SnoozeClicked(object sender, RoutedEventArgs e)
    {
        if (Reminders.SelectedItem is not ReminderEntry { IsDue: true } entry) return;
        try
        {
            _service.Snooze(entry.Id, DateTimeOffset.Now);
            Status.Text = "Reminder snoozed for 5 minutes.";
        }
        catch (Exception error) when (error is FormatException or IOException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Could not snooze the reminder. {error.Message}";
        }
    }

    private void RemoveClicked(object sender, RoutedEventArgs e)
    {
        if (Reminders.SelectedItem is not ReminderEntry entry) return;
        try
        {
            var dismiss = entry.IsDue && sender == Remove;
            if (dismiss)
                _service.Dismiss(entry, DateTimeOffset.Now);
            else
                _service.Remove(entry.Id);
            if (_editingId == entry.Id)
                ClearEditor();
            Status.Text = dismiss ? "Reminder dismissed." : "Reminder cancelled.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = $"Could not update the reminder. {error.Message}";
        }
    }
}
