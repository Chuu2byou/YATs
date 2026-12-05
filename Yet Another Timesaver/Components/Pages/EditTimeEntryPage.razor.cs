using Microsoft.AspNetCore.Components;
using Radzen;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary>Provides the time entry edit and delete dialog.</summary>
public partial class EditTimeEntryPage : ComponentBase
{
    [Parameter]
    public TimeEntry TimeEntry { get; set; } = default!;

    private TimeEntry editedTimeEntry = new();
    private string? errorMessage;

    // Copies the TimeEntry parameter to the editedTimeEntry field, so that changes can be made
    // without affecting the original TimeEntry
    protected override void OnParametersSet()
    {
        editedTimeEntry = TimeEntry;
    }

    private void OnSubmit(TimeEntry timeEntry)
    {
        // Checks, if the end and start time Parameters are valid, else, show an error message
        if (editedTimeEntry.EndTime.HasValue && editedTimeEntry.EndTime.Value <= editedTimeEntry.StartTime)
        {
            errorMessage = "The end time must be after the start time.";
            return;
        }

        // If the time entry is valid, reset the Error Message, close the dialog and return the time entry
        errorMessage = null;
        DialogService.Close(timeEntry);
    }

    private async Task OnDeleteClick()
    {
        //Safe guard to prevent accidental deletion of time entries
        var confirmed = await DialogService.Confirm(
            "Do you really want to delete this time entry?",
            "Delete TimeEntry",
            new ConfirmOptions { OkButtonText = "Delete", CancelButtonText = "Cancel" });

        //Closes the dialog and creates a DB Request to delete the time entry
        if (confirmed == true)
        {
            DialogService.Close(new TimeEntryDeleteRequest(editedTimeEntry.Id));
        }
    }
}
