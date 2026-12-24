namespace Yet_Another_Timesaver.Backend;

/// <summary>Stores calendar week view preferences and work time targets.</summary>
public class WeekViewSettings
{
    public DayOfWeek StartDay { get; set; } = DayOfWeek.Monday;
    public bool WorkWeekOnly { get; set; }

    /// <summary>Hours a regular work day should contain. Drives the year planner's day coloring.</summary>
    public double ShouldWorkHours { get; set; } = 8;

    /// <summary>Default settings: Monday, WorkWeekOnly = false, ShouldWorkHours = 8.</summary>
    public static WeekViewSettings Default => new();
}
