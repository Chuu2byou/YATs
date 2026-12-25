using Microsoft.AspNetCore.Components;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary>Provides the time entry creation dialog.</summary>
public partial class AddTimeEntryPage : ComponentBase
{
    [Parameter] public DateTime Start { get; set; }

    [Parameter] public DateTime End { get; set; }

    private readonly TimeEntry addedTimeEntry = new();
    private string? errorMessage;

    // If an input changes the Start or End parameters, the time Entry updates accordingly
    protected override void OnParametersSet()
    {
        addedTimeEntry.StartTime = Start;
        addedTimeEntry.EndTime = End;
    }

    private void OnSubmit(TimeEntry timeEntry)
    {
        // Checks, if the end and start time Parameters are valid, else, show an error message
        if (timeEntry.EndTime.HasValue && timeEntry.EndTime.Value <= timeEntry.StartTime)
        {
            errorMessage = "The end time must be after the start time.";
            return;
        }

        // If the time entry is valid, reset the Error Message, close the dialog and return the time entry
        errorMessage = null;
        DialogService.Close(timeEntry);
    }
}
