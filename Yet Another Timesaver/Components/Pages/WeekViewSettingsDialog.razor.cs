using Microsoft.AspNetCore.Components;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Components.Pages;

/// <summary>Configures calendar week view preferences.</summary>
public partial class WeekViewSettingsDialog : ComponentBase
{
    /// <summary>Gets or sets the dialog service, with default being Starting day = Monday and Workweek only = false</summary>
    [Parameter]
    public WeekViewSettings Settings { get; set; } = WeekViewSettings.Default;

    private WeekViewSettings changedSettings = new();

    // Ordered list of days of the week, from Monday -> Sunday
    private static readonly DayOfWeek[] OrderedDays =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    // Gives a list of available starting days, depending on WorkWeekOnly Setting
    private IEnumerable<DayOfWeek> AvailableStartDays =>
        changedSettings.WorkWeekOnly
            ? OrderedDays.Where(day => day != DayOfWeek.Saturday && day != DayOfWeek.Sunday)
            : OrderedDays;

    protected override void OnParametersSet()
    {
        // Creates a Copy of the current settings to allow for changes without modifying the original Settings until saved
        changedSettings = new WeekViewSettings
        {
            StartDay = Settings.StartDay,
            WorkWeekOnly = Settings.WorkWeekOnly,
            ShouldWorkHours = Settings.ShouldWorkHours
        };
    }

    private void OnWorkWeekOnlyChanged(bool value)
    {
        // If WorkWeekOnly is true and Startingday is Saturday/Sunday, set the Starting day to Monday
        if (value && (changedSettings.StartDay == DayOfWeek.Saturday || changedSettings.StartDay == DayOfWeek.Sunday))
        {
            changedSettings.StartDay = DayOfWeek.Monday;
        }
    }

    private void OnSaveClick()
    {
        DialogService.Close(changedSettings);
    }

    private void OnCancelClick()
    {
        DialogService.Close();
    }
}
