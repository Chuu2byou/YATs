using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary>Displays a read-only, yearly color-coded overview of booked working time.</summary>
public partial class Home : ComponentBase, IDisposable
{
    [Inject]
    private TimeService TimeService { get; set; } = default!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = default!;

    [Inject]
    private ILogger<Home> Logger { get; set; } = default!;

    private RadzenScheduler<TimeEntry> scheduler = default!;
    private IList<TimeEntry> TimeEntries = new List<TimeEntry>();

    // Shared with the calendar page's week view settings (same storage key)
    private WeekViewSettings workSettings = WeekViewSettings.Default;

    // Keeps the year planner's day/month names in English regardless of the app's German locale
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
    private CultureInfo? previousCulture;
    private CultureInfo? previousUICulture;

    // Prevents late continuations from touching the page after the user navigates away
    private bool disposed;

    // Serializes scheduler.Reload() calls, since overlapping reloads tear down/recreate Radzen's
    // internal Appointment components more aggressively - this narrows (does not eliminate) a
    // known Radzen.Blazor 12.1.2 bug where a stale resize callback can hit an already-disposed
    // Appointment's DotNetObjectReference and crash the whole circuit.
    private readonly SemaphoreSlim reloadGate = new(1, 1);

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

        // Load real settings here - JS interop isn't available during prerendering
        workSettings = await LoadWorkSettingsAsync();

        if (disposed)
        {
            return;
        }

        await SafeReloadSchedulerAsync();
    }

    // Colors each day slot based on booked vs. should-work hours. Matched by view type,
    // since View.Text is localized (e.g. "Planer" in German).
    // Wrapped in try/catch since this runs inside Radzen's own render pipeline.
    private void OnSlotRender(SchedulerSlotRenderEventArgs args)
    {
        try
        {
            if (args.View is not RadzenYearPlannerView)
            {
                return;
            }

            // Unwrap Radzen's AppointmentData wrapper to get back our TimeEntry
            var bookedHours = (args.Appointments ?? Enumerable.Empty<AppointmentData>())
                .Select(appointment => appointment.Data)
                .OfType<TimeEntry>()
                .Sum(entry => ((entry.EndTime ?? TimeService.Now) - entry.StartTime).TotalHours);

            args.Attributes["style"] = $"background-color: {CalculateDayColor(bookedHours, workSettings.ShouldWorkHours)};";
        }
        catch (Exception ex)
        {
            // Never let a day-coloring bug take the whole circuit down - log and leave the slot unstyled
            Logger.LogWarning(ex, "Failed to render a year planner day slot");
        }
    }

    // Tokyo Night themed red/green scale for how close a day is to its should-work target
    private static string CalculateDayColor(double bookedHours, double shouldWorkHours)
    {
        // No target and nothing booked -> stay neutral
        if (shouldWorkHours <= 0 && bookedHours <= 0)
        {
            return "transparent";
        }

        // Should have a booking but doesn't -> red
        if (bookedHours <= 0)
        {
            return "color-mix(in srgb, var(--tn-red) 55%, var(--app-card-bg))";
        }

        var ratio = shouldWorkHours > 0 ? bookedHours / shouldWorkHours : 1.0;

        return ratio switch
        {
            >= 1.0 => "color-mix(in srgb, var(--tn-green) 85%, black)", // dark green - target reached
            >= 0.6 => "color-mix(in srgb, var(--tn-green) 65%, var(--app-card-bg))", // green - mostly booked
            _ => "color-mix(in srgb, var(--tn-green) 35%, var(--app-card-bg))" // light green - partially booked
        };
    }

    // Opens the shared settings dialog to edit the should-work hours
    private async Task OpenWorkTimeSettingsAsync()
    {
        var result = await DialogService.OpenAsync<WeekViewSettingsDialog>("Settings",
            new Dictionary<string, object?> { { "Settings", workSettings } });

        if (disposed)
        {
            return;
        }

        if (result is WeekViewSettings updated)
        {
            workSettings = updated;
            await SaveWorkSettingsAsync();

            if (disposed)
            {
                return;
            }

            await SafeReloadSchedulerAsync();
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
        catch (JSDisconnectedException)
        {
            // Circuit already gone, e.g. user navigated away mid-call
        }

        return WeekViewSettings.Default;
    }

    private async Task SaveWorkSettingsAsync()
    {
        try
        {
            var json = JsonSerializer.Serialize(workSettings);
            await JSRuntime.InvokeVoidAsync("calendarSettings.save", json);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    // Reloads the scheduler. Serialized via. reloadGate so overlapping calls (e.g. a settings
    // change followed immediately by navigating away) don't compound Radzen's internal
    // Appointment teardown/recreate churn. Tolerates a disconnected circuit and any exception
    // from Radzen's own internal reload/layout logic - a crash here must never escape.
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
            Logger.LogWarning(ex, "Failed to reload the year planner scheduler");
        }
        finally
        {
            reloadGate.Release();
        }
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

    // Restores the ambient culture so other pages (e.g. Calendar, which supports German) are unaffected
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
