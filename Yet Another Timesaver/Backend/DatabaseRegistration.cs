using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Yet_Another_Timesaver.Backend;

public static class DatabaseRegistration
{
    public static IServiceCollection AddAppDbContext(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var usePostgres = !environment.IsDevelopment() || configuration.GetValue<bool>("Database:UsePostgres");
        var inMemoryDatabaseName = $"YATs-Development-{Guid.NewGuid():N}";

        services.AddDbContext<AppDbContext>(options =>
        {
            if (usePostgres)
            {
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"));
            }
            else
            {
                options.UseInMemoryDatabase(inMemoryDatabaseName);
            }
        });

        return services;
    }
}
