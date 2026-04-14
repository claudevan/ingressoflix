using IngressoFlix.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IngressoFlix.Infrastructure;

/// <summary>
/// Factory de design-time para geração de migrations sem precisar de infraestrutura em execução.
/// Usada pelo comando: dotnet ef migrations add
/// </summary>
public sealed class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=ingressoflix_design;Username=postgres;Password=postgres",
                npgsql => npgsql.MigrationsAssembly("IngressoFlix.Infrastructure"))
            .Options;

        return new AppDbContext(options);
    }
}

