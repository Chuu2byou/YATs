namespace Yet_Another_Timesaver.Backend;

/// <summary>Stores calendar week view preferences.</summary>
public class WeekViewSettings
{
    public DayOfWeek StartDay { get; set; } = DayOfWeek.Monday;
    public bool WorkWeekOnly { get; set; }

    /// <summary>
    /// Returns a default instance of <see cref="WeekViewSettings"/> with
    /// <see cref="DayOfWeek.Monday"/> and
    /// <see cref="WorkWeekOnly"/> set to <c>false</c>.
    /// </summary>
    public static WeekViewSettings Default => new();
}
