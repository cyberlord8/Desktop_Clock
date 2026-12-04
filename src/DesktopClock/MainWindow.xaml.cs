using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopClock.Core;

namespace DesktopClock;

public partial class MainWindow : Window
{
    private static readonly Brush PrimaryText = new SolidColorBrush(Color.FromRgb(245, 247, 251));
    private static readonly Brush SecondaryText = new SolidColorBrush(Color.FromRgb(166, 176, 194));
    private static readonly Brush AccentText = new SolidColorBrush(Color.FromRgb(131, 229, 209));

    private readonly ObservableCollection<ClockDefinition> _clocks = [];
    private readonly ClockTimeService _timeService = new();
    private readonly ISettingsStore _settingsStore = new JsonClockSettingsStore(GetSettingsPath());
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private MenuItem _showDateMenuItem = null!;
    private MenuItem _alwaysOnTopMenuItem = null!;
    private MenuItem _verticalLayoutMenuItem = null!;
    private MenuItem _horizontalLayoutMenuItem = null!;
    private bool _showDate = true;
    private ClockLayout _layout = ClockLayout.Vertical;
    private ClockSettings _settings = ClockSettings.Default;

    private readonly ReminderService _reminders;
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsStore.Load();
        _showDate = _settings.ShowDate;
        _layout = _settings.Layout;
        Topmost = _settings.AlwaysOnTop;
        foreach (var clockId in _settings.ClockIds ?? [])
        {
            var clock = ClockCatalog.Find(clockId);
            if (clock is not null && !_clocks.Contains(clock)) _clocks.Add(clock);
        }

        if (_clocks.Count == 0) _clocks.Add(ClockCatalog.Default[0]);
        _reminders = new ReminderService(this);
        Closing += (_, e) =>
        {
            if (_exiting || !_reminders.HasReminders) return;
            e.Cancel = true;
            SaveSettings();
            _ = Dispatcher.InvokeAsync(_reminders.HideClock);
        };
        BuildContextMenu();
        _timer.Tick += Timer_Tick;
        RenderClocks();
    }

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();

        var manageClocks = new MenuItem { Header = "Manage clocks..." };
        manageClocks.Click += (_, _) => ManageClocks();

        _showDateMenuItem = new MenuItem { Header = "Show date", IsCheckable = true, IsChecked = _showDate };
        _showDateMenuItem.Click += (_, _) =>
        {
            _showDate = _showDateMenuItem.IsChecked;
            RenderClocks();
            SaveSettings();
        };

        _alwaysOnTopMenuItem = new MenuItem { Header = "Always on top", IsCheckable = true, IsChecked = Topmost };
        _alwaysOnTopMenuItem.Click += (_, _) =>
        {
            Topmost = _alwaysOnTopMenuItem.IsChecked;
            SaveSettings();
        };

        var layoutMenu = new MenuItem { Header = "Layout" };
        _verticalLayoutMenuItem = new MenuItem
        {
            Header = "Vertical",
            IsCheckable = true,
        };
        _horizontalLayoutMenuItem = new MenuItem
        {
            Header = "Horizontal",
            IsCheckable = true,
        };
        _verticalLayoutMenuItem.Click += (_, _) => SetLayout(ClockLayout.Vertical);
        _horizontalLayoutMenuItem.Click += (_, _) => SetLayout(ClockLayout.Horizontal);
        layoutMenu.Items.Add(_verticalLayoutMenuItem);
        layoutMenu.Items.Add(_horizontalLayoutMenuItem);

        var minimizeToTray = new MenuItem { Header = "Minimize to tray" };
        minimizeToTray.Click += (_, _) => _reminders.HideClock();

        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => Exit();

        var reminders = new MenuItem { Header = "Timers and alarms..." };
        reminders.Click += (_, _) => _reminders.ShowWindow();

        menu.Items.Add(manageClocks);
        menu.Items.Add(reminders);
        menu.Items.Add(_showDateMenuItem);
        menu.Items.Add(_alwaysOnTopMenuItem);
        menu.Items.Add(layoutMenu);
        menu.Items.Add(new Separator());
        menu.Items.Add(minimizeToTray);
        menu.Items.Add(exit);
        ContextMenu = menu;
    }

    internal void Exit()
    {
        _exiting = true;
        Close();
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (IsVisible && WindowState != WindowState.Minimized) RenderClocks();
    }

    private void SetLayout(ClockLayout layout)
    {
        if (_layout == layout) return;

        _layout = layout;
        RenderClocks();
        SaveSettings();
    }

    private void RenderClocks()
    {
        ClockStack.Children.Clear();
        ClockStack.Orientation = _layout == ClockLayout.Horizontal
            ? Orientation.Horizontal
            : Orientation.Vertical;

        foreach (var clock in _clocks)
        {
            var reading = _timeService.GetReading(clock, DateTimeOffset.Now);
            var row = new Border
            {
                MinWidth = _layout == ClockLayout.Horizontal ? 112 : 0,
                Padding = _layout == ClockLayout.Horizontal
                    ? new Thickness(8, 2, 8, 2)
                    : new Thickness(0, 2, 0, 2),
                Background = Brushes.Transparent,
                ToolTip = $"{reading.City} · {reading.TimeZoneId}",
            };

            var city = new TextBlock
            {
                Text = reading.City.ToUpperInvariant(),
                Foreground = SecondaryText,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = _layout == ClockLayout.Horizontal
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = _layout == ClockLayout.Horizontal
                    ? new Thickness(0)
                    : new Thickness(0, 0, 12, 0),
            };

            var readingStack = new StackPanel
            {
                HorizontalAlignment = _layout == ClockLayout.Horizontal
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Right,
            };
            var timeText = new TextBlock
            {
                Text = reading.TimeText,
                Foreground = PrimaryText,
                FontSize = 25,
                FontWeight = FontWeights.Light,
                FontFamily = new FontFamily("Segoe UI"),
                LineHeight = 25,
                TextAlignment = _layout == ClockLayout.Horizontal
                    ? TextAlignment.Center
                    : TextAlignment.Right,
            };
            TextOptions.SetTextFormattingMode(timeText, TextFormattingMode.Display);
            Typography.SetNumeralAlignment(timeText, FontNumeralAlignment.Tabular);
            readingStack.Children.Add(timeText);

            if (_showDate)
            {
                readingStack.Children.Add(new TextBlock
                {
                    Text = reading.DateText,
                    Foreground = AccentText,
                    FontSize = 9,
                    HorizontalAlignment = _layout == ClockLayout.Horizontal
                        ? HorizontalAlignment.Center
                        : HorizontalAlignment.Right,
                });
            }

            if (_layout == ClockLayout.Horizontal)
            {
                var tile = new StackPanel();
                tile.Children.Add(city);
                tile.Children.Add(readingStack);
                row.Child = tile;
            }
            else
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(city, 0);
                Grid.SetColumn(readingStack, 1);
                grid.Children.Add(city);
                grid.Children.Add(readingStack);
                row.Child = grid;
            }

            row.MouseLeftButtonDown += Window_MouseLeftButtonDown;
            ClockStack.Children.Add(row);
        }

        _showDateMenuItem.IsChecked = _showDate;
        _alwaysOnTopMenuItem.IsChecked = Topmost;
        _verticalLayoutMenuItem.IsChecked = _layout == ClockLayout.Vertical;
        _horizontalLayoutMenuItem.IsChecked = _layout == ClockLayout.Horizontal;
    }

    private void ManageClocks()
    {
        var dialog = new ManageClocksWindow(_clocks.ToArray())
        {
            Owner = this,
        };

        if (dialog.ShowDialog() != true) return;

        _clocks.Clear();
        foreach (var clock in dialog.SelectedClocks) _clocks.Add(clock);
        RenderClocks();
        SaveSettings();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (HasVisibleSavedPosition())
        {
            Left = _settings.Left!.Value;
            Top = _settings.Top!.Value;
        }
        else
        {
            Left = SystemParameters.WorkArea.Right - ActualWidth - 24;
            Top = SystemParameters.WorkArea.Bottom - ActualHeight - 24;
        }

        _timer.Start();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _timer.Stop();
        _reminders.Dispose();
        SaveSettings();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try
        {
            DragMove();
            SaveSettings();
        }
        catch (InvalidOperationException)
        {
            // The mouse can be released before DragMove takes ownership.
        }
    }

    private bool HasVisibleSavedPosition()
    {
        if (!_settings.Left.HasValue || !_settings.Top.HasValue) return false;

        var left = _settings.Left.Value;
        var top = _settings.Top.Value;
        var right = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth;
        var bottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

        return left < right && left + ActualWidth > SystemParameters.VirtualScreenLeft
            && top < bottom && top + ActualHeight > SystemParameters.VirtualScreenTop;
    }

    private void SaveSettings()
    {
        double? left = double.IsNaN(Left) ? null : Left;
        double? top = double.IsNaN(Top) ? null : Top;
        _settings = new ClockSettings(
            _showDate,
            Topmost,
            left,
            top,
            _clocks.Select(clock => clock.Id).ToArray(),
            _layout);
        _settingsStore.Save(_settings);
    }

    private static string GetSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "DesktopClock", "settings.json");
    }
}
