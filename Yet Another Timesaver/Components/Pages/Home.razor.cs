using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using System.Text.Json;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary> Displays the landing page with a read-only, yearly color-coded overview of booked working time </summary>
public partial class Home : ComponentBase, IDisposable
{
    [Inject]
    private TimeService TimeService { get; set; } = default!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = default!;

    private RadzenScheduler<TimeEntry> scheduler = default!;

    private IList<TimeEntry> TimeEntries = new List<TimeEntry>();

    // Work time settings are shared with the calendar's week view settings (same storage key),
    // so the "should-work" target only has to be configured once via. the Settings dialog
    private WeekViewSettings workSettings = WeekViewSettings.Default;

    // The scheduler's weekday/month abbreviations are pinned to English, regardless of the app's
    // German localization support, so the year overview always reads consistently
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");

    // The ambient culture captured before overriding it, so it can be restored once this page is left
    private CultureInfo? previousCulture;
    private CultureInfo? previousUICulture;

    /// <summary>
    /// before the View is rendered, we load every TimeEntry from the backend and convert them to
    /// local time, so that they are available for the year planner's day cell coloring.
    /// The ambient UI culture is also temporarily pinned to English here, since some of
    /// RadzenScheduler's built-in chrome text (e.g. the "Today" button, view labels) appears to
    /// follow the ambient culture rather than the Culture parameter.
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
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // if not first render, do nothing
        if (!firstRender)
        {
            return;
        }

        // On first render, load the previously saved work time settings for the year planner
        // (Default ShouldWorkHours = 8h). JS interop is only safe here, since this method is not
        // invoked during static prerendering (unlike OnInitializedAsync).
        workSettings = await LoadWorkSettingsAsync();

        // Reload the Scheduler to properly apply and render the loaded settings
        await scheduler.Reload();
    }

    // Colors each day slot of the year planner based on the ratio of booked hours to the configured
    // "should work" time. We match the view by its concrete type rather than its Text property,
    // since Text is localized (e.g. "Planer" in German instead of "Planner" in English) and would
    // otherwise never match under non-English UI cultures.
    private void OnSlotRender(SchedulerSlotRenderEventArgs args)
    {
        if (args.View is not RadzenYearPlannerView)
        {
            return;
        }

        // args.Appointments wraps each matching item in Radzen's own AppointmentData container
        // rather than exposing TimeEntry directly, so the original item is unwrapped via. its
        // Data property (the same convention used by SchedulerAppointmentRenderEventArgs<TItem>
        // elsewhere in this app, e.g. Calendar.razor.cs's OnTimeEntryRender)
        var bookedHours = (args.Appointments ?? Enumerable.Empty<AppointmentData>())
            .Select(appointment => appointment.Data)
            .OfType<TimeEntry>()
            .Sum(entry => ((entry.EndTime ?? TimeService.Now) - entry.StartTime).TotalHours);

        args.Attributes["style"] = $"background-color: {CalculateDayColor(bookedHours, workSettings.ShouldWorkHours)};";
    }

    // Calculates a Tokyo Night themed color based on how close the booked hours are to the required
    // "should work" time. color-mix() blends the theme's green/red accent tokens with the card
    // background, so light/medium/dark shades automatically stay in tune with the Tokyo Night City
    // theme defined in app.css
    private static string CalculateDayColor(double bookedHours, double shouldWorkHours)
    {
        // No hours required on this day (target set to 0) and nothing booked -> stay neutral
        if (shouldWorkHours <= 0 && bookedHours <= 0)
        {
            return "transparent";
        }

        // A day that should have a booking but doesn't -> red
        if (bookedHours <= 0)
        {
            return "color-mix(in srgb, var(--tn-red) 55%, var(--app-card-bg))";
        }

        var ratio = shouldWorkHours > 0 ? bookedHours / shouldWorkHours : 1.0;

        return ratio switch
        {
            >= 1.0 => "color-mix(in srgb, var(--tn-green) 85%, black)",              // dark green - target reached or exceeded
            >= 0.6 => "color-mix(in srgb, var(--tn-green) 65%, var(--app-card-bg))", // green - most of the day booked
            _ => "color-mix(in srgb, var(--tn-green) 35%, var(--app-card-bg))"       // light green - some hours booked
        };
    }

    // Opens the shared settings dialog (also used by the calendar page) to edit the should-work hours
    private async Task OpenWorkTimeSettingsAsync()
    {
        var result = await DialogService.OpenAsync<WeekViewSettingsDialog>("Settings",
            new Dictionary<string, object?> { { "Settings", workSettings } });

        if (result is WeekViewSettings updated)
        {
            workSettings = updated;
            await SaveWorkSettingsAsync();
            await scheduler.Reload();
        }
    }

    // Loads the shared settings from localStorage, or returns the defaults if none exist
    private async Task<WeekViewSettings> LoadWorkSettingsAsync()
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

        return WeekViewSettings.Default;
    }

    private async Task SaveWorkSettingsAsync()
    {
        var json = JsonSerializer.Serialize(workSettings);
        await JSRuntime.InvokeVoidAsync("calendarSettings.save", json);
    }

    // Converts a TimeEntry's StartTime and EndTime to local time using the TimeService
    private TimeEntry ToLocal(TimeEntry entry)
    {
        return new TimeEntry
        {
            Id = entry.Id,
            Description = entry.Description,
            StartTime = TimeService.ToLocal(entry.StartTime),
            EndTime = TimeService.ToLocal(entry.EndTime)
        };
    }

    // Restores the ambient culture that was active before this page pinned it to English,
    // so other pages (e.g. the Calendar page, which supports German) are not affected
    public void Dispose()
    {
        if (previousCulture is not null)
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        if (previousUICulture is not null)
        {
            CultureInfo.CurrentUICulture = previousUICulture;
        }
    }
}
