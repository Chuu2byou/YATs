using Microsoft.AspNetCore.Components;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary>Displays and manages the time tracking dashboard.</summary>
public partial class TimeTracking
{ 
    [Inject]
    private TimeService TimeService { get; set; } = default!;

    private TimeEntry? currentTimeBooking;
    private bool IsWorking = false;

    private string StartTime = "--:--";
    private string EndTime = "--:--";

    private DateTime? SelectedDate;

    //Gets a String which calculates the sum of all hours for the current day
    private string TodayHours => FormatHours(Entries.Where(entry => entry.StartTime.Date == TimeService.Today));

    private string WeekHours
    {
        get
        {
            var today = TimeService.Today;

            //Calculate the date of the most recent Monday, since DayOfWeek starts with Sunday (0)
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

            //Calculate the sum of all hours for the current week (from Monday to today)
            return FormatHours(Entries.Where(entry =>
                entry.StartTime.Date >= monday && entry.StartTime.Date <= today));
        }
    }

    //If IsWorking is true, the work status is "Active", otherwise it is "Inactive"
    private string WorkStatus =>
        IsWorking ? "Active" : "Inactive";

    //Same here in the Description
    private string StatusDescription =>
        IsWorking
            ? "Your work session is in progress."
            : "No active work session.";

    private string CurrentDate =>
        TimeService.Today.ToString("dddd, dd. MMMM yyyy");

    private List<TimeEntry> Entries = new();

    // Gets the list of time entries filtered by the selected date, or all entries if no date is selected
    private IEnumerable<TimeEntry> FilteredEntries =>
        SelectedDate is null
            ? Entries
            : Entries.Where(entry => entry.StartTime.Date == SelectedDate.Value.Date);

    //When the component is initialized, the current date is set to today and the list of entires is being filled via. the TimeService.
    //After that, the displayed booking is updated
    protected override async Task OnInitializedAsync()
    {
        SelectedDate = TimeService.Today;
        Entries = (await TimeService.GetAllAsync())
            .Select(ToLocal)
            .ToList();
        UpdateDisplayedBooking();
    }

    private async Task StartWork()
    {
        // Create a new time entry with the current time as the start time and no end time
        var savedEntry = await TimeService.AddAsync(new TimeEntry
        {
            Description = "Work time",
            StartTime = TimeService.Now
        });
        currentTimeBooking = ToLocal(savedEntry);
        Entries.Add(currentTimeBooking);
        Entries = Entries.ToList();
        IsWorking = true;
        StartTime = currentTimeBooking.StartTime.ToString("T");
        EndTime = "--:--";
    }

    private async Task StopWork()
    {
        // If there is no current time booking, do nothing and return
        if (currentTimeBooking is null)
        {
            return;
        }

        currentTimeBooking.EndTime = TimeService.Now;
        // Update the time entry in the database and trow exception if it no longer exists
        if (!await TimeService.UpdateAsync(currentTimeBooking.Id, currentTimeBooking))
        {
            throw new InvalidOperationException($"Time entry {currentTimeBooking.Id} no longer exists.");
        }

        EndTime = currentTimeBooking.EndTime.Value.ToString("T");
        IsWorking = false;
        currentTimeBooking = null;
        Entries = Entries.ToList();
    }

    private async Task DeleteEntry(TimeEntry entry)
    {
        // Check if the time entry still exists in the database and throw an exception if it does not
        if (!await TimeService.DeleteAsync(entry.Id))
        {
            throw new InvalidOperationException($"Time entry {entry.Id} no longer exists.");
        }

        Entries.Remove(entry);
        Entries = Entries.ToList();
        UpdateDisplayedBooking();
    }

    private async Task RefreshData()
    {
        // Refresh the list of time entries from the database and update the displayed booking
        Entries = (await TimeService.GetAllAsync())
            .Select(ToLocal)
            .ToList();
        UpdateDisplayedBooking();
    }

    // Find the current time booking (the first one with no end time) and update the displayed start and end times accordingly
    private void UpdateDisplayedBooking()
    {
        currentTimeBooking = Entries
            .Where(entry => entry.EndTime is null)
            .OrderByDescending(entry => entry.StartTime)
            .FirstOrDefault();
        IsWorking = currentTimeBooking is not null;

        if (currentTimeBooking is not null)
        {
            StartTime = currentTimeBooking.StartTime.ToString("T");
            EndTime = "--:--";
            return;
        }

        var latestEntry = Entries
            .Where(entry => entry.StartTime.Date == TimeService.Today)
            .OrderByDescending(entry => entry.StartTime)
            .FirstOrDefault();
        StartTime = latestEntry?.StartTime.ToString("T") ?? "--:--";
        EndTime = latestEntry?.EndTime?.ToString("T") ?? "--:--";
    }

    private TimeEntry ToLocal(TimeEntry entry)
    {
        // Converts the start and end times of a given time entry to Local time via TimeService
        return new TimeEntry
        {
            Id = entry.Id,
            Description = entry.Description,
            StartTime = TimeService.ToLocal(entry.StartTime),
            EndTime = TimeService.ToLocal(entry.EndTime)
        };
    }

    private string FormatHours(IEnumerable<TimeEntry> entries)
    {
        // Calculate the total duration of all time entries in the given IEnumerable and format it as a string
        var duration = entries.Aggregate(
            TimeSpan.Zero,
            (total, entry) => total + ((entry.EndTime ?? TimeService.Now) - entry.StartTime));
        return $"{(int)duration.TotalHours} hrs {duration.Minutes:00} min.";
    }
}
