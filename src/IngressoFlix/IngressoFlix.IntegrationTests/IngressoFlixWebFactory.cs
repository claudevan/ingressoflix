using IngressoFlix.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace IngressoFlix.IntegrationTests;

/// <summary>
/// Factory que sobe containers reais de PostgreSQL e Redis via Testcontainers
/// e reconfigura a aplicação para apontar para eles.
/// Todos os testes de integração herdam desta classe.
/// </summary>
public class IngressoFlixWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("ingressoflix_test")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    public HttpClient Client { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        // Sobe containers em paralelo — antes de criar o cliente
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        Client = CreateClient();
    }

    public new async Task DisposeAsync()
    {
        await _postgres.StopAsync();
        await _redis.StopAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // ── Sobrescreve connection strings ANTES dos serviços serem registrados ──
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis",    _redis.GetConnectionString());

        // ── Desabilita OTLP exporter em testes (Jaeger não está disponível) ───
        builder.UseSetting("Observability:OtlpEndpoint", "http://localhost:4317");

        builder.ConfigureServices(services =>
        {
            // ── Remove e reregistra AppDbContext com container de teste ──────────
            var dbDescriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbDescriptor is not null)
                services.Remove(dbDescriptor);

            services.AddDbContext<AppDbContext>(opts =>
                opts.UseNpgsql(_postgres.GetConnectionString()));

            // ── Remove e reregistra IConnectionMultiplexer com container de teste ─
            var multiplexerDescriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(IConnectionMultiplexer));
            if (multiplexerDescriptor is not null)
                services.Remove(multiplexerDescriptor);

            services.AddSingleton<IConnectionMultiplexer>(
                ConnectionMultiplexer.Connect(_redis.GetConnectionString()));

            // ── Remove e reregistra IDistributedCache (Redis) ────────────────────
            var cacheDescriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(IDistributedCache));
            if (cacheDescriptor is not null)
                services.Remove(cacheDescriptor);

            services.AddStackExchangeRedisCache(opts =>
                opts.Configuration = _redis.GetConnectionString());

            // ── Roda migrations no banco de teste ─────────────────────────────────
            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.ExecuteSqlRaw("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            db.Database.Migrate();
        });
    }
}
