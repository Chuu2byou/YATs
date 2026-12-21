namespace Yet_Another_Timesaver.Backend;

/// <summary>Stores calendar week view preferences and work time targets.</summary>
public class WeekViewSettings
{
    public DayOfWeek StartDay { get; set; } = DayOfWeek.Monday;
    public bool WorkWeekOnly { get; set; }

    /// <summary>
    /// The amount of hours a regular work day should contain. Used by the year planner
    /// on the home page to calculate how "full" a day's booked time is.
    /// </summary>
    public double ShouldWorkHours { get; set; } = 8;

    /// <summary>
    /// Returns a default instance of <see cref="WeekViewSettings"/> with
    /// <see cref="DayOfWeek.Monday"/>, <see cref="WorkWeekOnly"/> set to <c>false</c>
    /// and <see cref="ShouldWorkHours"/> set to 8 hours.
    /// </summary>
    public static WeekViewSettings Default => new();
}
