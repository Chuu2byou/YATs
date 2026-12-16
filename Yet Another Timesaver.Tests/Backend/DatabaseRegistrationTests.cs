using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;
using Yet_Another_Timesaver.Backend;

namespace Yet_Another_Timesaver.Tests.Backend;

public sealed class DatabaseRegistrationTests
{
    [Theory]
    [InlineData("Development", false, "Microsoft.EntityFrameworkCore.InMemory")]
    [InlineData("Development", true, "Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData("Production", false, "Npgsql.EntityFrameworkCore.PostgreSQL")]
    public void AddAppDbContext_SelectsExpectedProvider(
        string environmentName,
        bool usePostgres,
        string expectedProvider)
    {
        var services = CreateServices(environmentName, usePostgres);
        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(expectedProvider, db.Database.ProviderName);
    }

    [Fact]
    public async Task AddAppDbContext_SharesInMemoryDatabaseAcrossScopes()
    {
        var services = CreateServices("Development", usePostgres: false);
        await using var serviceProvider = services.BuildServiceProvider();

        await using (var firstScope = serviceProvider.CreateAsyncScope())
        {
            var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
            firstDb.TimeEntries.Add(new TimeEntry
            {
                Description = "Temporary work",
                StartTime = new DateTime(2026, 1, 14, 9, 0, 0)
            });
            await firstDb.SaveChangesAsync();
        }

        await using var secondScope = serviceProvider.CreateAsyncScope();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await secondDb.TimeEntries.SingleAsync();

        Assert.Equal("Temporary work", entry.Description);
    }

    private static ServiceCollection CreateServices(string environmentName, bool usePostgres)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:UsePostgres"] = usePostgres.ToString(),
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=yats;Username=yats;Password=yats"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppDbContext(configuration, new TestHostEnvironment(environmentName));
        return services;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = typeof(DatabaseRegistrationTests).Assembly.FullName!;
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}