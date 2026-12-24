using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary> Displays and manages time entries in a calendar </summary>
public partial class Calendar : ComponentBase, IDisposable
{
    [Inject]
    private TimeService TimeService { get; set; } = default!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = default!;

    [Inject]
    private ILogger<Calendar> Logger { get; set; } = default!;

    // Radzen Scheduler Predefined Variables
    private RadzenScheduler<TimeEntry> scheduler = default!;
    private RadzenDayView? dayView;
    private RadzenWeekView? weekView;
    private RadzenMonthView? monthView;

    // Data (List of TimeEntries)
    private IList<TimeEntry> TimeEntries = new List<TimeEntry>();

    // View state
    private int selectedView = 1;
    // Selected View (0 = Day [we don't use the day component, but it exists], 1 = Week, 2 = Month)
    private bool viewReady;

    // Time range for the Week View
    private readonly TimeSpan dayStart = TimeSpan.Zero;
    private readonly TimeSpan dayEnd = new TimeSpan(23, 59, 59);

    // Week view settings
    private WeekViewSettings weekViewSettings = WeekViewSettings.Default;
    private CultureInfo weekViewCulture = CreateCulture(WeekViewSettings.Default.StartDay);

    // Keeps day/month names in English regardless of the app's German locale
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
    private CultureInfo? previousCulture;
    private CultureInfo? previousUICulture;

    // Weekly work time progress (shown above the scheduler)
    private double weeklyBookedHours;
    private double weeklyTargetHours = WeekViewSettings.Default.ShouldWorkHours * 5;
    private double weeklyProgressPercent;
    private string weeklyProgressColor = "var(--tn-comment)";

    // Used by calendarLayout.js to position the progress bar above the weekday header row
    private ElementReference schedulerWrapperRef;
    private ElementReference progressBarRef;

    // Prevents late continuations from touching the page after the user navigates away
    private bool disposed;

    // Serializes scheduler.Reload() calls, since overlapping reloads tear down/recreate Radzen's
    // internal Appointment components more aggressively - this narrows (does not eliminate) a
    // known Radzen.Blazor 12.1.2 bug where a stale resize callback can hit an already-disposed
    // Appointment's DotNetObjectReference and crash the whole circuit.
    private readonly SemaphoreSlim reloadGate = new(1, 1);

    // Shifts 0-based weekday index to match the Radzen Scheduler's rendered column position
    private const int DayColumnOffset = 2;

    // Calculates the column index for Saturday and Sunday based on the start day of the week
    private int SaturdayColumnIndex =>
        ((int)DayOfWeek.Saturday - (int)weekViewSettings.StartDay + 7) % 7 + DayColumnOffset;

    private int SundayColumnIndex =>
        ((int)DayOfWeek.Sunday - (int)weekViewSettings.StartDay + 7) % 7 + DayColumnOffset;

    // Hides the Saturday and Sunday columns based on week view Settings and the selected view (1 = Week) via. wd-hide-{columnIndex} CSS class
    private string WeekendHideClass =>
        weekViewSettings.WorkWeekOnly && selectedView == 1
            ? $"wd-hide-{SaturdayColumnIndex} wd-hide-{SundayColumnIndex}"
            : string.Empty;

    // Sets mutliple CSS classes for the Radzen Scheduler via. Variable, since the Scheduler component does not support multiple class attributes
    private string SchedulerCssClass => $"app-page app-page--full {WeekendHideClass}";

    /// <summary>
    /// before the View is rendered,we load every TimeEntry from the backend and convert them to local time,
    /// so that they are displayed correctly in the Scheduler component.
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        previousCulture = CultureInfo.CurrentCulture;
        previousUICulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = EnglishCulture;
        CultureInfo.CurrentUICulture = EnglishCulture;

        TimeEntries = (await TimeService.GetAllAsync())
            .Select(ToLocal)
            .ToList();

        RecalculateWeeklyProgress();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            //On first render, load the previous week view settings (starting day, WorkViewToggle and ShouldWorkHours)
            //for the Scheduler (Default Start = Monday, WorkWeekOnly = false, ShouldWorkHours = 8)
            weekViewSettings = await LoadWeekViewSettingsAsync();

            if (disposed)
            {
                return;
            }

            weekViewCulture = CreateCulture(weekViewSettings.StartDay);
            RecalculateWeeklyProgress();

            if (weekView is not null)
            {
                await scheduler.SelectView(weekView);
            }

            // Reload the Scheduler to properly apply and render the Settings
            await SafeReloadSchedulerAsync();

            if (disposed)
            {
                return;
            }

            viewReady = true;
            StateHasChanged();
        }

        if (disposed)
        {
            return;
        }

        // Keeps the progress bar above the weekday header row after every render
        await SafeInvokeVoidAsync("calendarLayout.position", schedulerWrapperRef, progressBarRef);
    }

    /// <summary>
    /// Based on a given index, change and render diffent View with monthView being default
    /// </summary>
    private async Task OnViewChange(int index)
    {
        selectedView = index;
        ISchedulerView? view = index switch { 0 => dayView, 1 => weekView, _ => monthView };
        if (view is not null)
        {
            await scheduler.SelectView(view);
            await SafeReloadSchedulerAsync();
        }
    }

    private async Task OpenWeekViewSettingsAsync()
    {
        //Invokes DialogService to open WeekViewSettingsDialog
        var result = await DialogService.OpenAsync<WeekViewSettingsDialog>("Week View Settings",
            new Dictionary<string, object?> { { "Settings", weekViewSettings } });

        if (disposed)
        {
            return;
        }

        //If the a Value inside the WeekViewSettingsDialog was changed,
        //the WeekViewSettings of the Calendar will be updated und the Scheduler will be reloaded
        if (result is WeekViewSettings updated)
        {
            weekViewSettings = updated;
            weekViewCulture = CreateCulture(weekViewSettings.StartDay);
            RecalculateWeeklyProgress();
            await SaveWeekViewSettingsAsync();

            if (disposed)
            {
                return;
            }

            await SafeReloadSchedulerAsync();
        }
    }

    // Loads saved week view settings from localStorage, or returns the defaults if none exist
    private async Task<WeekViewSettings> LoadWeekViewSettingsAsync()
    {
        try
        {
            var json = await JSRuntime.InvokeAsync<string?>("calendarSettings.load");
            if (!string.IsNullOrEmpty(json))
            {
                var loaded = JsonSerializer.Deserialize<WeekViewSettings>(json);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch (JSException)
        {
        }
        catch (JSDisconnectedException)
        {
            // Circuit already gone, e.g. user navigated away mid-call
        }

        return WeekViewSettings.Default;
    }

    private async Task SaveWeekViewSettingsAsync()
    {
        await SafeInvokeVoidAsync("calendarSettings.save", JsonSerializer.Serialize(weekViewSettings));
    }

    // Clones a fixed English culture with FirstDayOfWeek overridden, since RadzenScheduler reads the week start from culture
    private static CultureInfo CreateCulture(DayOfWeek startDay)
    {
        var culture = (CultureInfo)EnglishCulture.Clone();
        culture.DateTimeFormat.FirstDayOfWeek = startDay;
        return culture;
    }

    // Reloads the scheduler. Serialized via. reloadGate so overlapping calls (e.g. a settings
    // change followed immediately by a page switch) don't compound Radzen's internal Appointment
    // teardown/recreate churn. Tolerates a disconnected circuit and any exception from Radzen's
    // own internal reload/layout logic - a crash here must never escape.
    private async Task SafeReloadSchedulerAsync()
    {
        await reloadGate.WaitAsync();
        try
        {
            if (disposed)
            {
                return;
            }

            await scheduler.Reload();
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Failed to reload the calendar scheduler");
        }
        finally
        {
            reloadGate.Release();
        }
    }

    // Thin InvokeVoidAsync wrapper that swallows a disconnected circuit
    private async Task SafeInvokeVoidAsync(string identifier, params object?[] args)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync(identifier, args);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    // Recalculates this week's (Monday-Sunday) booked hours vs. the weekly target for the progress bar
    private void RecalculateWeeklyProgress()
    {
        var today = TimeService.Today;

        //Calculate the date of the most recent Monday, since DayOfWeek starts with Sunday (0)
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);

        weeklyBookedHours = TimeEntries
            .Where(entry => entry.StartTime.Date >= monday && entry.StartTime.Date <= sunday)
            .Sum(entry => ((entry.EndTime ?? TimeService.Now) - entry.StartTime).TotalHours);

        // Assumes a standard Monday-Friday work week, regardless of the WorkWeekOnly display toggle
        weeklyTargetHours = weekViewSettings.ShouldWorkHours * 5;

        weeklyProgressPercent = weeklyTargetHours > 0
            ? Math.Clamp(weeklyBookedHours / weeklyTargetHours * 100, 0, 100)
            : 0;

        weeklyProgressColor = CalculateProgressColor(weeklyBookedHours, weeklyTargetHours);
    }

    // Tokyo Night themed red/green scale, same logic as the home page's year planner
    private static string CalculateProgressColor(double bookedHours, double targetHours)
    {
        if (targetHours <= 0)
        {
            return "var(--tn-comment)";
        }

        if (bookedHours <= 0)
        {
            return "color-mix(in srgb, var(--tn-red) 55%, var(--app-card-bg))";
        }

        var ratio = bookedHours / targetHours;

        return ratio switch
        {
            >= 1.0 => "color-mix(in srgb, var(--tn-green) 85%, black)",
            >= 0.6 => "color-mix(in srgb, var(--tn-green) 65%, var(--app-card-bg))",
            _ => "color-mix(in srgb, var(--tn-green) 35%, var(--app-card-bg))"
        };
    }

    // Highlights the current day in month and week view
    private void OnSlotRender(SchedulerSlotRenderEventArgs args)
    {
        if (args.View?.Text == "Month" && args.Start.Date == TimeService.Today)
        {
            args.Attributes["style"] =
                "background: var(--rz-scheduler-highlight-background-color, rgba(255,220,40,.2));";
        }

        if ((args.View?.Text == "Week" || args.View?.Text == "Day") && args.Start.Hour > 8 && args.Start.Hour < 19)
        {
            args.Attributes["style"] =
                "background: var(--rz-scheduler-highlight-background-color, rgba(255,220,40,.2));";
        }
    }

    //Gives different colors to the TimeEntries based on their Description
    private void OnTimeEntryRender(SchedulerAppointmentRenderEventArgs<TimeEntry> args)
    {
        if (args.Data?.Description == "Birthday")
        {
            args.Attributes["style"] = "background: red";
        }

        if (args.Data?.Description == "Vacation")
        {
            args.Attributes["style"] = "background: green";
        }

        if (args.Data?.Description == "Sick Leave")
        {
            args.Attributes["style"] = "background: pink";
        }
    }

    // Open AddTimeEntryPage dialog via. DialogService and add the new TimeEntry to the backend
    private async Task CreateTimeBooking()
    {
        var timeBooking = await DialogService.OpenAsync<AddTimeEntryPage>("Add TimeEntry",
            new Dictionary<string, object?>
                //As default, the Start is set to the current time and the End is set to 30 minutes later
                { { "Start", TimeService.Now }, { "End", TimeService.Now.AddMinutes(30) } });

        if (disposed)
        {
            return;
        }

        if (timeBooking is TimeEntry entry)
        {
            await TryAddEntryAsync(entry);
        }
    }

    // Open AddTimeEntryPage dialog via. DialogService when a calendar Cell is clicked and add the new TimeEntry to the backend
    private async Task OnSlotSelect(SchedulerSlotSelectEventArgs args)
    {
        var data = await DialogService.OpenAsync<AddTimeEntryPage>("Add TimeEntry",
            new Dictionary<string, object?> { { "Start", args.Start }, { "End", args.End } });

        if (disposed)
        {
            return;
        }

        if (data is TimeEntry entry)
        {
            await TryAddEntryAsync(entry);
        }
    }

    private async Task OnTimeEntrySelect(SchedulerAppointmentSelectEventArgs<TimeEntry> args)
    {
        //If no entry is selected, do nothing
        if (args.Data is not { } selectedEntry)
        {
            return;
        }

        var copy = new TimeEntry
        {
            Id = selectedEntry.Id,
            StartTime = selectedEntry.StartTime,
            EndTime = selectedEntry.EndTime,
            Description = selectedEntry.Description
        };

        //Open EditTimeEntryPage dialog via. DialogService
        var data = await DialogService.OpenAsync<EditTimeEntryPage>("Edit TimeEntry",
            new Dictionary<string, object?> { { "TimeEntry", copy } });

        if (disposed)
        {
            return;
        }

        switch (data)
        {
            //If the user requests to delete the TimeEntry, try to delete it from the backend and remove it from the list of TimeEntries
            case TimeEntryDeleteRequest deleteRequest:
                await TryDeleteEntryAsync(deleteRequest.Id, selectedEntry);
                break;

            //If the user requests to update the TimeEntry, try to update it in the backend and update the selected entry with the new values
            case TimeEntry updatedEntry:
                if (await TrySaveExistingEntryAsync(updatedEntry))
                {
                    selectedEntry.StartTime = updatedEntry.StartTime;
                    selectedEntry.EndTime = updatedEntry.EndTime;
                    selectedEntry.Description = updatedEntry.Description;
                }
                break;
        }

        if (disposed)
        {
            return;
        }

        //recalculate the weekly progress, since the edited/deleted entry's hours may affect this week's total
        RecalculateWeeklyProgress();
        //reload the Scheduler to update any changes made to the TimeEntries
        await SafeReloadSchedulerAsync();
    }

    private async Task OnTimeEntryMove(SchedulerAppointmentMoveEventArgs args)
    {
        // Find the dragged time entry based on data
        var draggedTimeEntry = TimeEntries.FirstOrDefault(x => x == args.Appointment?.Data);
        if (draggedTimeEntry is null)
        {
            return;
        }

        var duration = draggedTimeEntry.EndTime - draggedTimeEntry.StartTime;
        if (duration is null)
        {
            return;
        }

        var newStart = args.SlotDate.TimeOfDay == TimeSpan.Zero
            //if no time is given, use the original start time's time of day, otherwise use the slot date's time
            ? args.SlotDate.Date.Add(draggedTimeEntry.StartTime.TimeOfDay)
            : args.SlotDate;

        var originalStart = draggedTimeEntry.StartTime;
        var originalEnd = draggedTimeEntry.EndTime;

        draggedTimeEntry.StartTime = newStart;
        draggedTimeEntry.EndTime = newStart.Add(duration.Value);

        if (!await TrySaveExistingEntryAsync(draggedTimeEntry))
        {
            draggedTimeEntry.StartTime = originalStart;
            draggedTimeEntry.EndTime = originalEnd;
        }

        if (disposed)
        {
            return;
        }

        RecalculateWeeklyProgress();
        await SafeReloadSchedulerAsync();
    }

    private async Task OnTimeEntryResize(SchedulerAppointmentResizeEventArgs args)
    {
        // Find the resized time entry based on data
        var resizedTimeEntry = TimeEntries.FirstOrDefault(x => x == args.Appointment?.Data);
        if (resizedTimeEntry is null)
        {
            return;
        }

        // Makes sure, that the new end time is after the start time. Otherwise, show an error message and reload the scheduler
        if (args.End <= args.Start)
        {
            ShowError("The end time must be after the start time.");
            await SafeReloadSchedulerAsync();
            return;
        }

        var originalStart = resizedTimeEntry.StartTime;
        var originalEnd = resizedTimeEntry.EndTime;

        resizedTimeEntry.StartTime = args.Start;
        resizedTimeEntry.EndTime = args.End;

        if (!await TrySaveExistingEntryAsync(resizedTimeEntry))
        {
            resizedTimeEntry.StartTime = originalStart;
            resizedTimeEntry.EndTime = originalEnd;
        }

        if (disposed)
        {
            return;
        }

        RecalculateWeeklyProgress();
        await SafeReloadSchedulerAsync();
    }

    private async Task TryAddEntryAsync(TimeEntry entry)
    {
        // Try to add the new entry to the backend and add it to the list of TimeEntries, if successful. Otherwise, show an error message
        try
        {
            TimeEntries.Add(ToLocal(await TimeService.AddAsync(entry)));

            if (disposed)
            {
                return;
            }

            RecalculateWeeklyProgress();
            await SafeReloadSchedulerAsync();
        }
        catch (InvalidTimeRangeException ex)
        {
            ShowError(ex.Message);
        }
    }

    private async Task<bool> TrySaveExistingEntryAsync(TimeEntry entry)
    {
        // Try to update the existing entry in the backend. If successful, return true. Else, show an error message and return false
        try
        {
            if (!await TimeService.UpdateAsync(entry.Id, entry))
            {
                ShowError("This time entry no longer exists.");
                return false;
            }

            return true;
        }
        catch (InvalidTimeRangeException ex)
        {
            ShowError(ex.Message);
            return false;
        }
    }

    private async Task TryDeleteEntryAsync(int id, TimeEntry selectedEntry)
    {
        // Try to delete the entry from the backend. If successful, remove it from the list of TimeEntries. Else, show an error message
        if (await TimeService.DeleteAsync(id))
        {
            TimeEntries.Remove(selectedEntry);
        }
        else
        {
            ShowError("This time entry no longer exists.");
        }
    }

    private void ShowError(string message)
    {
        // Show an error notification using Radzen's NotificationService
        NotificationService.Notify(new NotificationMessage
        {
            Severity = NotificationSeverity.Error,
            Summary = "Booking error",
            Detail = message,
            Duration = 4000
        });
    }

    private TimeEntry ToLocal(TimeEntry entry)
    {
        // Converts a TimeEntry's StartTime and EndTime to local time using the TimeService
        return new TimeEntry
        {
            Id = entry.Id,
            Description = entry.Description,
            StartTime = TimeService.ToLocal(entry.StartTime),
            EndTime = TimeService.ToLocal(entry.EndTime)
        };
    }

    // Restores the ambient culture that was active before this page pinned it to English
    public void Dispose()
    {
        disposed = true;

        if (previousCulture is not null)
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        if (previousUICulture is not null)
        {
            CultureInfo.CurrentUICulture = previousUICulture;
        }

        reloadGate.Dispose();
    }
}
