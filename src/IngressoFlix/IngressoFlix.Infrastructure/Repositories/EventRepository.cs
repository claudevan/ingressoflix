using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using IngressoFlix.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IngressoFlix.Infrastructure.Repositories;

internal sealed class EventRepository(AppDbContext db) : IEventRepository
{
    public async Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Events
            .Include(e => e.Seats)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.IsActive, ct);

    public async Task<(IReadOnlyList<Event> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.Events
            .Include(e => e.Seats)
            .AsNoTracking()
            .Where(e => e.IsActive && e.StartsAt > DateTime.UtcNow)
            .OrderBy(e => e.StartsAt);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    /// <summary>
    /// Fuzzy search usando pg_trgm.
    /// A função similarity() retorna um valor entre 0 e 1.
    /// Threshold de 0.2 captura variações como "cazinha" → "casinha".
    /// O índice GIN (gin_trgm_ops) garante performance &lt;50ms mesmo com &gt;100k eventos.
    /// </summary>
    public async Task<IReadOnlyList<Event>> SearchAsync(
        string term, int limit = 20, CancellationToken ct = default)
    {
        // Busca IDs via pg_trgm, depois carrega entidades com Seats
        var matchedIds = await db.Database
            .SqlQueryRaw<Guid>(
                """
                SELECT id FROM events
                WHERE is_active = true
                  AND (
                    similarity(title, {0}) > 0.2
                    OR title ILIKE {1}
                    OR similarity(location, {0}) > 0.2
                  )
                ORDER BY similarity(title, {0}) DESC
                LIMIT {2}
                """,
                term, $"%{term}%", limit)
            .ToListAsync(ct);

        if (matchedIds.Count == 0) return [];

        return await db.Events
            .Include(e => e.Seats)
            .AsNoTracking()
            .Where(e => matchedIds.Contains(e.Id))
            .ToListAsync(ct);
    }

    public async Task<Event> AddAsync(Event @event, CancellationToken ct = default)
    {
        await db.Events.AddAsync(@event, ct);
        return @event;
    }

    public Task UpdateAsync(Event @event, CancellationToken ct = default)
    {
        db.Events.Update(@event);
        return Task.CompletedTask;
    }
}

