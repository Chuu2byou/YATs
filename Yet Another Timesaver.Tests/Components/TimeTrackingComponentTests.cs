using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Yet_Another_Timesaver.Backend;
using Yet_Another_Timesaver.Components.Pages;
using Yet_Another_Timesaver.Tests;

namespace Yet_Another_Timesaver.Tests.Components;

public sealed class TimeTrackingComponentTests
{
    [Fact]
    public async Task Initialize_DisplaysTodayAndCurrentWeekHours()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(dbOptions);
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var timeService = new TimeService(db, new TestAuthenticationStateProvider());
        context.Services.AddSingleton(timeService);
        var today = timeService.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        await timeService.AddAsync(new TimeEntry
        {
            Description = "Today's work",
            StartTime = today.AddHours(8),
            EndTime = today.AddHours(10)
        });
        if (today.DayOfWeek != DayOfWeek.Monday)
        {
            await timeService.AddAsync(new TimeEntry
            {
                Description = "Earlier this week",
                StartTime = today.AddDays(-1).AddHours(8),
                EndTime = today.AddDays(-1).AddHours(9)
            });
        }

        await timeService.AddAsync(new TimeEntry
        {
            Description = "Last week",
            StartTime = monday.AddDays(-1).AddHours(8),
            EndTime = monday.AddDays(-1).AddHours(16)
        });
        await timeService.AddAsync(new TimeEntry
        {
            Description = "Tomorrow",
            StartTime = today.AddDays(1).AddHours(8),
            EndTime = today.AddDays(1).AddHours(12)
        });

        var component = context.Render<TimeTracking>();

        var todayEntry = Assert.Single(component.FindAll("tbody tr"),
            tableRow => tableRow.TextContent.Contains("Today's work", StringComparison.Ordinal));
        Assert.Contains("08:00", todayEntry.TextContent);
        Assert.Contains("10:00", todayEntry.TextContent);

        var cards = component.FindAll(".rz-card");
        var todayCard = Assert.Single(cards,
            card => card.TextContent.Contains("Hours recorded today", StringComparison.Ordinal));
        var weekCard = Assert.Single(cards,
            card => card.TextContent.Contains("Total hours this week", StringComparison.Ordinal));
        Assert.Contains("2 hrs 00 min.", todayCard.TextContent);
        Assert.Contains(today.DayOfWeek == DayOfWeek.Monday ? "2 hrs 00 min." : "3 hrs 00 min.",
            weekCard.TextContent);
    }

    [Fact]
    public async Task DeleteEntry_RemovesActiveSessionAndResetsStatus()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(dbOptions);
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var timeService = new TimeService(db, new TestAuthenticationStateProvider());
        context.Services.AddSingleton(timeService);
        await timeService.AddAsync(new TimeEntry
        {
            Description = "Active session",
            StartTime = timeService.Today.AddHours(8)
        });

        var component = context.Render<TimeTracking>();

        Assert.Contains("Active", component.Markup);
        Assert.Contains("Active session", component.Markup);
        await component.Find("tbody tr button").ClickAsync();

        Assert.Empty(await db.TimeEntries.ToListAsync());
        Assert.DoesNotContain("Active session", component.Markup);
        Assert.Contains("Inactive", component.Markup);
        Assert.Contains("Start work", component.Markup);
        Assert.DoesNotContain("End work", component.Markup);
    }

    [Fact]
    public async Task StartAndStopWork_UpdatesTheDisplayedSessionAndEntry()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(dbOptions);
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(new TimeService(db, new TestAuthenticationStateProvider()));

        var component = context.Render<TimeTracking>();

        Assert.Contains("Start work", component.Markup);
        await component.FindAll("button")
            .Single(button => button.TextContent.Contains("Start work", StringComparison.Ordinal))
            .ClickAsync();

        Assert.Contains("Active", component.Markup);
        Assert.Contains("Your work session is in progress.", component.Markup);
        Assert.Contains("End work", component.Markup);
        var entry = Assert.Single(await db.TimeEntries.ToListAsync());
        Assert.Null(entry.EndTime);

        await component.FindAll("button")
            .Single(button => button.TextContent.Contains("End work", StringComparison.Ordinal))
            .ClickAsync();

        Assert.Contains("Inactive", component.Markup);
        Assert.Contains("No active work session.", component.Markup);
        Assert.Contains("Start work", component.Markup);
        entry = await db.TimeEntries.SingleAsync();
        Assert.NotNull(entry.EndTime);
        Assert.True(entry.EndTime >= entry.StartTime);
    }

    [Fact]
    public async Task Initialize_RestoresAnExistingOpenWorkSession()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(dbOptions);
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(new TimeService(db, new TestAuthenticationStateProvider()));
        db.TimeEntries.Add(new TimeEntry
        {
            UserId = 1,
            Description = "Existing work session",
            StartTime = new DateTime(2025, 1, 15, 8, 30, 0, DateTimeKind.Utc)
        });
        await db.SaveChangesAsync();

        var component = context.Render<TimeTracking>();

        Assert.Contains("Active", component.Markup);
        Assert.Contains("Your work session is in progress.", component.Markup);
        Assert.Contains("End work", component.Markup);
        Assert.DoesNotContain("Start work", component.Markup);
        Assert.Null((await db.TimeEntries.SingleAsync()).EndTime);
    }
}