# Developer Backlog

## Implemented

### Timers and Alarms

- Create one-shot countdown Timers and clock-time Alarms from natural-language requests. Preview the schedule before confirming. The parser runs independently of the WPF interface.
- Repeat Alarms daily, on a named weekday each week, or on an ordinal weekday each month. For example, “Play scrabble every second Wednesday at 4 PM.”
- Edit an existing reminder's time or repeat rule in place. The original schedule stays active until the change is saved. Saving a Timer edit starts the revised countdown.
- List, cancel, and dismiss reminders. Schedules persist across app restarts, and overdue reminders appear when the app reopens. For repeating Alarms, the latest missed occurrence appears.
- Snooze a due reminder for five minutes. Snoozes persist across restarts. A repeating Alarm keeps its regular schedule.

### Windows tray and application icon

- **Minimize to tray** hides the clock while reminders continue running. The tray menu can restore the clock, open **Timers and alarms**, or exit the application.
- **Exit** closes the application from the clock menu. **Exit Desktop Clock** does the same from the tray.
- The Twin Clocks icon is used for the Windows executable, app windows, and tray.

## Planned

### Timer and reminder enhancements

- Add dedicated pause, resume, and restart controls for Timers.
- Expand snooze beyond the fixed five-minute option and refine handling of missed reminders.
- Expand natural-language coverage and explore optional LLM-backed parsing.

### Stopwatch

Add an elapsed-time tool for measuring how long something has been happening, with start, pause, resume, reset, and lap support.

### Pomodoro and focus mode

Add a guided focus workflow built on Timers, with configurable work periods, short breaks, long breaks, and an optional cycle count.

### Personal routines

Let the user define repeatable, time-aware routines made from Timers, Alarms, calendar context, and reminder actions.

Examples:

- “Weekdays at 4 PM: remind me to feed the dogs.”
- “At 9:30 PM: start wind-down mode and remind me to prepare for bed.”
- “After my work Timer ends: start a 10-minute break.”

Routines should be explicit and user-controlled. The clock may suggest patterns later, but it must not silently create routines from observed behavior.

### Focus Shield

Add an intentional focus state that reduces interruptions while the user is working or concentrating.

#### Initial implementation direction

- Start with a clock-local shield that suppresses non-urgent clock-owned popup reminders and minimizes visual activity.
- Tie the shield to a Timer, Pomodoro work period, or manually selected duration.
- Show a quiet status indicator and the remaining focus time.
- Restore normal reminder behavior automatically when the focus period ends or the user exits the shield.
- Preserve urgent or explicitly escalated reminders according to the user's settings.

#### Follow-up scope

- Explore optional integration with Windows notification or focus controls.
- Decide whether calendar events should be allowed through during focus time.
- Add per-routine and per-reminder exceptions.

### Escalating reminders

Allow a reminder to become more noticeable over time when it has not been acknowledged.

#### Initial scope

- Support configurable escalation stages, such as popup, repeated popup, sound, and persistent overlay.
- Allow stages to repeat at configurable intervals until the reminder is acknowledged, dismissed, or snoozed.
- Let the user set a maximum number of attempts or a final escalation behavior.
- Respect quiet hours, Focus Shield, and per-reminder urgency settings.
- Record acknowledgement state so an escalation does not restart unexpectedly after an application restart.

Escalation should be opt-in and especially useful for reminders such as medication, cooking, pet care, or appointments. It must remain possible to dismiss or snooze an escalating reminder without disabling unrelated reminders.

### Timezone converter

Add a tool for converting a date and time between the configured clocks, for example, “What time is 9 AM Phoenix in Tokyo?” Account for daylight-saving rules and date changes.

### Meeting planner

Add a way to compare the local working or waking hours of multiple configured cities and identify reasonable overlapping meeting windows.

### World-clock improvements

Enhance clock readings with optional contextual information:

- UTC offset.
- Daylight-saving status or transition warning.
- Sunrise and sunset.
- Day/night indicator.

### Display customization

Add user-selectable presentation options:

- 12-hour or 24-hour time.
- Show or hide seconds.
- Configurable date format.
- Themes and accent colors.
- Widget opacity.
- Font size.

### Widget controls

Add controls for the desktop widget itself:

- Lock or unlock its position.
- Click-through mode.
- Keyboard shortcut to show or hide it.
- Per-monitor placement and display preferences.

### Windows integration

Integrate more naturally with Windows:

- Start with Windows.
- Native reminder notifications and notification customization.
- Configurable reminder sounds.

### Screen-saver mode

Add a full-screen presentation that displays the configured clocks while the user is away. It should reuse the core clock model and reading logic without changing widget mode behavior.

### Calendar context

Add optional calendar-oriented information:

- Weekday and week number.
- Local holidays.
- “Days until” events.

### Now / Next / Until

Create a unified time-awareness view that answers what is happening now, what is coming next, and how long remains until it happens.

#### Initial scope

- **Now:** show the current clock state, active Timer, current calendar event, or focus session.
- **Next:** identify the nearest upcoming Alarm, Timer completion, calendar event, or other configured time-based item.
- **Until:** show a live countdown to the selected upcoming item.
- Allow configurable local popup reminders before eligible items, such as 30 minutes, 15 minutes, 5 minutes, and at start.
- Allow reminder periods to be configured globally and overridden for an individual item where appropriate.
- Support dismiss, snooze, and quiet-hours behavior.
- Make the same information available to natural-language queries such as “What’s next?” and “How long until my meeting?”

#### Reminder behavior

Clock-owned popup reminders are opt-in and independently configurable. They may summarize read-only calendar data, but they must not modify provider calendars or silently replace the provider's own reminder settings.

### Read-only calendar awareness

Connect to Google Calendar and Microsoft 365/Outlook calendars in read-only mode so the clock can provide schedule context without becoming a calendar editor.

#### Initial scope

- Let the user connect a Google Calendar account or Microsoft account through the provider's sign-in flow.
- Let the user choose which calendars are visible.
- Show the next calendar event and a countdown in the clock's **Now / Next / Until** view.
- Show useful availability context such as “busy until 2:30 PM.”
- Make upcoming events available to natural-language queries such as “What’s next?” and “How long until my meeting?”
- Cache enough event data to remain useful when the network is temporarily unavailable.
- Preserve event time zones, all-day events, recurring events, cancellations, and private-event limitations.

#### Domain boundary

Calendar events remain read-only external schedule data. They are not Timers or Alarms. The clock may eventually offer to create a separate local Alarm before an event, but it must not silently duplicate the calendar provider's own reminders.

#### Explicitly out of scope

- Creating, editing, or deleting calendar events.
- Two-way synchronization.
- Attendee management or meeting invitations.
- Replacing the calendar provider's native reminder system.

### Voice and AI input

Expand natural-language interaction beyond creating Timers and Alarms. Potential requests include:

- “Set a timer for 25 minutes.”
- “What time is it in Berlin?”
- “Show me cities where it’s currently morning.”

Keep this behind a structured command interface so voice recognition or an LLM can be added without coupling the rest of the application to a provider.
