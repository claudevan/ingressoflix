using IngressoFlix.Application.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace IngressoFlix.Infrastructure.Cache;

/// <summary>
/// Implementação de cache usando Redis via IDistributedCache.
/// Cache-aside pattern: a aplicação lê do cache; em miss, lê do banco e popula o cache.
/// TTL padrão: 5 minutos.
/// Invalidação: por chave exata ou por prefixo (scan + delete).
/// </summary>
internal sealed class RedisCacheService(
    IDistributedCache cache,
    StackExchange.Redis.IConnectionMultiplexer redis)
    : ICacheService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var bytes = await cache.GetAsync(key, ct);
        if (bytes is null || bytes.Length == 0) return default;

        return JsonSerializer.Deserialize<T>(bytes, SerializerOptions);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromMinutes(5)
        };
        await cache.SetAsync(key, bytes, options, ct);
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
        => cache.RemoveAsync(key, ct);

    /// <summary>
    /// Remove todas as chaves que começam com o prefixo dado.
    /// Usa SCAN do Redis para não bloquear o servidor (evita KEYS *).
    /// </summary>
    public async Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        var server = redis.GetServers().FirstOrDefault();
        if (server is null) return;

        var db = redis.GetDatabase();
        await foreach (var key in server.KeysAsync(pattern: $"{prefix}*").WithCancellation(ct))
            await db.KeyDeleteAsync(key);
    }
}

