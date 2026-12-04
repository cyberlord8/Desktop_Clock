# Desktop Clock

A small native WPF desktop widget for displaying local time and a configurable stack of city clocks.

## Features

- Floating, draggable clock widget
- Always-on-top behavior
- Multiple city clocks with configurable order
- Vertical or horizontal clock layout
- Optional date display
- One-shot timers and one-shot or repeating alarms with natural-language entry
- Per-user settings persisted between launches
- A framework-independent core library for time-zone and settings logic

This project is currently focused on Windows because the desktop host uses WPF.

## Requirements

- Windows
- .NET 10 SDK to build and run from source

The published self-contained executable does not require a separate .NET installation.

## Run from source

From the repository root:

```powershell
dotnet run --project src/DesktopClock/DesktopClock.csproj
```

## Run the tests

The test project is a small console executable rather than a test-framework project. Run it with:

```powershell
dotnet run --project tests/DesktopClock.Core.Tests/DesktopClock.Core.Tests.csproj
```

## Create a self-contained Windows release

```powershell
dotnet publish src/DesktopClock/DesktopClock.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  --output publish/DesktopClock-win-x64
```

The `publish/` directory is intentionally ignored by Git. Upload release packages through GitHub Releases instead of committing generated binaries to the source repository.

## Timers and alarms

Right-click the widget and choose **Timers and alarms**. Enter a request such as “Remind me in 20 minutes to check the oven” or “Set an alarm for 4 PM to feed the dogs”. Select **Preview**, check the details, and select **Confirm and schedule**. Timers start at confirmation. Alarms use Windows local time, and a time without a date means the next occurrence.

The reminder window opens when an item is due. Select the item to cancel it before it fires or dismiss it afterward. Right-click the widget and choose **Minimize to tray** to hide the clock while timers and alarms keep running. Double-click the Desktop Clock tray icon or choose **Show clock** from its menu to restore the widget. **Exit** on the widget menu or **Exit Desktop Clock** on the tray menu closes the application. Overdue reminders appear when Desktop Clock next starts, and due reminders stay in the list until dismissed.

Reminders are stored in a separate file at `%APPDATA%\DesktopClock\reminders.json`.

To change a reminder, select it and choose **Edit**. Change the prefilled schedule, select **Preview**, then **Save changes**. Saving a timer edit starts the new duration from confirmation.

When a reminder is due, choose **Snooze 5 minutes** to hear it again in five minutes. Snoozing is saved across restarts and preserves the repeat rule.

Repeating alarms accept requests such as “Remind me to feed the dogs every day at 6 PM”, “Every Wednesday at 8 PM”, or “Every third Friday at 3:45 AM”. Preview shows the repeat rule and first occurrence. Dismissing a reminder keeps the next occurrence scheduled. **Cancel repeating alarm** stops the series. If Desktop Clock was closed, it shows the latest missed occurrence.

## Settings

The application stores its settings per user at:

```text
%APPDATA%\DesktopClock\settings.json
```

## Repository layout

```text
src/DesktopClock.Core/       Core clock, time-zone, and settings logic
src/DesktopClock/            WPF desktop application
tests/                       Executable tests for the core library
prototype/                   Exploratory browser prototypes
docs/adr/                    Architecture decision records
GLOSSARY.md                  Project terminology
```

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE).
