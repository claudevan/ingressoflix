using IngressoFlix.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IngressoFlix.IntegrationTests;

internal static class IntegrationTestDatabaseCleaner
{
    public static async Task ResetAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE tickets, seats, orders, events RESTART IDENTITY CASCADE;");
    }
}

