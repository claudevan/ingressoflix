using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using IngressoFlix.Domain.Orders;
using IngressoFlix.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IngressoFlix.Infrastructure.Repositories;

internal sealed class OrderRepository(AppDbContext db) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Orders
            .Include(o => o.Tickets)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<Order?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default)
        => await db.Orders
            .Include(o => o.Tickets)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.IdempotencyKey == key, ct);

    public async Task<Order> AddAsync(Order order, CancellationToken ct = default)
    {
        await db.Orders.AddAsync(order, ct);
        return order;
    }

    public Task UpdateAsync(Order order, CancellationToken ct = default)
    {
        db.Orders.Update(order);
        return Task.CompletedTask;
    }
}

internal sealed class SeatRepository(AppDbContext db) : ISeatRepository
{
    /// <summary>
    /// SELECT FOR UPDATE — lock pessimista no PostgreSQL.
    /// Garante que duas transações concorrentes não possam reservar o mesmo assento.
    /// Deve ser chamado dentro de uma transação ativa.
    /// </summary>
    public async Task<Seat?> GetByIdWithLockAsync(Guid seatId, CancellationToken ct = default)
        => await db.Seats
            .FromSqlRaw(
                """
                SELECT id, event_id, seat_number, section, price, status, reserved_at, sold_at, xmin
                FROM seats
                WHERE id = {0}
                FOR UPDATE
                """,
                seatId)
            .FirstOrDefaultAsync(ct);

    public async Task<Seat?> GetByIdAsync(Guid seatId, CancellationToken ct = default)
        => await db.Seats.FindAsync([seatId], ct);

    public async Task<IReadOnlyList<Seat>> GetByEventIdAsync(Guid eventId, CancellationToken ct = default)
        => await db.Seats
            .AsNoTracking()
            .Where(s => s.EventId == eventId)
            .OrderBy(s => s.Section).ThenBy(s => s.SeatNumber)
            .ToListAsync(ct);

    public Task UpdateAsync(Seat seat, CancellationToken ct = default)
    {
        db.Seats.Update(seat);
        return Task.CompletedTask;
    }
}

