using IngressoFlix.Domain.Events;
using IngressoFlix.Domain.Orders;

namespace IngressoFlix.Application.Abstractions;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Order?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default);
    Task<Order> AddAsync(Order order, CancellationToken ct = default);
    Task UpdateAsync(Order order, CancellationToken ct = default);
}

public interface ISeatRepository
{
    /// <summary>
    /// Obtém assento com pessimistic lock (SELECT FOR UPDATE) para evitar venda dupla.
    /// Deve ser chamado dentro de uma transação.
    /// </summary>
    Task<Seat?> GetByIdWithLockAsync(Guid seatId, CancellationToken ct = default);

    Task<Seat?> GetByIdAsync(Guid seatId, CancellationToken ct = default);
    Task<IReadOnlyList<Seat>> GetByEventIdAsync(Guid eventId, CancellationToken ct = default);
    Task UpdateAsync(Seat seat, CancellationToken ct = default);
}

