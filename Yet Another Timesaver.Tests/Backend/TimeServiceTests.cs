using Microsoft.EntityFrameworkCore;
using Xunit;
using Yet_Another_Timesaver.Backend;
using Yet_Another_Timesaver.Tests;

namespace Yet_Another_Timesaver.Tests.Backend;

public sealed class TimeServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly TimeService _timeService;

    public TimeServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(options);
        _timeService = new TimeService(_db, new TestAuthenticationStateProvider());
    }

    [Theory]
    [InlineData(2026, 1, 14, 8)]
    [InlineData(2026, 7, 14, 7)]
    public async Task AddAsync_ConvertsBerlinTimeToUtc(int year, int month, int day, int expectedUtcHour)
    {
        var localStart = new DateTime(year, month, day, 9, 15, 0);
        var entry = new TimeEntry
        {
            Id = 42,
            Description = "Work time",
            StartTime = localStart,
            EndTime = localStart.AddMinutes(30)
        };

        var savedEntry = await _timeService.AddAsync(entry);

        Assert.NotEqual(42, savedEntry.Id);
        Assert.Equal(DateTimeKind.Utc, savedEntry.StartTime.Kind);
        Assert.Equal(new DateTime(year, month, day, expectedUtcHour, 15, 0, DateTimeKind.Utc), savedEntry.StartTime);
        Assert.Equal(savedEntry.StartTime.AddMinutes(30), savedEntry.EndTime);
        Assert.Equal(localStart, _timeService.ToLocal(savedEntry.StartTime));
    }

    [Theory]
    [InlineData(2026, 1, 14, 8, 30, 9, 30)]
    [InlineData(2026, 7, 14, 7, 30, 9, 30)]
    [InlineData(2026, 3, 29, 0, 30, 1, 30)]
    [InlineData(2026, 3, 29, 1, 30, 3, 30)]
    [InlineData(2026, 10, 25, 0, 30, 2, 30)]
    [InlineData(2026, 10, 25, 1, 30, 2, 30)]
    public void ToLocal_ConvertsUtcAcrossBerlinTimeChanges(
        int year,
        int month,
        int day,
        int utcHour,
        int utcMinute,
        int expectedLocalHour,
        int expectedLocalMinute)
    {
        var utcTime = new DateTime(year, month, day, utcHour, utcMinute, 0, DateTimeKind.Utc);

        var localTime = _timeService.ToLocal(utcTime);

        Assert.Equal(new DateTime(year, month, day, expectedLocalHour, expectedLocalMinute, 0), localTime);
    }

    [Fact]
    public void ToLocal_ReturnsNullForMissingEndTime()
    {
        DateTime? utcTime = null;

        Assert.Null(_timeService.ToLocal(utcTime));
    }

    [Fact]
    public async Task AddGetUpdateAndDeleteAsync_ManagesTimeEntries()
    {
        var startTime = new DateTime(2026, 1, 14, 9, 0, 0);
        var addedEntry = await _timeService.AddAsync(new TimeEntry
        {
            Description = "Initial work",
            StartTime = startTime,
            EndTime = startTime.AddHours(1)
        });

        var loadedEntry = await _timeService.GetByIdAsync(addedEntry.Id);
        var allEntries = await _timeService.GetAllAsync();
        Assert.NotNull(loadedEntry);
        Assert.Single(allEntries);
        Assert.Equal("Initial work", loadedEntry.Description);

        var updatedStartTime = new DateTime(2026, 1, 14, 10, 0, 0);
        var updated = await _timeService.UpdateAsync(addedEntry.Id, new TimeEntry
        {
            Description = "Updated work",
            StartTime = updatedStartTime,
            EndTime = updatedStartTime.AddHours(2)
        });

        Assert.True(updated);
        loadedEntry = await _timeService.GetByIdAsync(addedEntry.Id);
        Assert.NotNull(loadedEntry);
        Assert.Equal("Updated work", loadedEntry.Description);
        Assert.Equal(updatedStartTime, _timeService.ToLocal(loadedEntry.StartTime));
        Assert.Equal(updatedStartTime.AddHours(2), _timeService.ToLocal(loadedEntry.EndTime));

        Assert.True(await _timeService.DeleteAsync(addedEntry.Id));
        Assert.Null(await _timeService.GetByIdAsync(addedEntry.Id));
        Assert.False(await _timeService.DeleteAsync(addedEntry.Id));
    }

    [Fact]
    public async Task AddAsync_PreservesAnOpenEndTime()
    {
        var savedEntry = await _timeService.AddAsync(new TimeEntry
        {
            Description = "Open work session",
            StartTime = new DateTime(2026, 7, 14, 9, 15, 0)
        });

        Assert.Null(savedEntry.EndTime);
        Assert.Null((await _timeService.GetByIdAsync(savedEntry.Id))?.EndTime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AddAsync_RejectsAnEndTimeThatIsNotAfterStart(int endTimeOffsetMinutes)
    {
        var startTime = new DateTime(2026, 7, 14, 9, 15, 0);

        await Assert.ThrowsAsync<InvalidTimeRangeException>(() => _timeService.AddAsync(new TimeEntry
        {
            Description = "Invalid work",
            StartTime = startTime,
            EndTime = startTime.AddMinutes(endTimeOffsetMinutes)
        }));

        Assert.Empty(await _timeService.GetAllAsync());
    }

    [Fact]
    public async Task UpdateAsync_RejectsAnInvalidRangeWithoutChangingTheEntry()
    {
        var startTime = new DateTime(2026, 7, 14, 9, 15, 0);
        var savedEntry = await _timeService.AddAsync(new TimeEntry
        {
            Description = "Valid work",
            StartTime = startTime,
            EndTime = startTime.AddHours(1)
        });

        await Assert.ThrowsAsync<InvalidTimeRangeException>(() => _timeService.UpdateAsync(savedEntry.Id, new TimeEntry
        {
            Description = "Invalid work",
            StartTime = startTime,
            EndTime = startTime
        }));

        var unchangedEntry = await _timeService.GetByIdAsync(savedEntry.Id);
        Assert.NotNull(unchangedEntry);
        Assert.Equal("Valid work", unchangedEntry.Description);
        Assert.Equal(startTime.AddHours(1), _timeService.ToLocal(unchangedEntry.EndTime));
    }

    [Fact]
    public async Task GetUpdateAndDeleteAsync_ReturnExpectedResultsForMissingEntries()
    {
        var missingId = 999;

        Assert.Null(await _timeService.GetByIdAsync(missingId));
        Assert.False(await _timeService.UpdateAsync(missingId, new TimeEntry
        {
            Description = "Missing work",
            StartTime = new DateTime(2026, 7, 14, 9, 15, 0)
        }));
        Assert.False(await _timeService.DeleteAsync(missingId));
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}