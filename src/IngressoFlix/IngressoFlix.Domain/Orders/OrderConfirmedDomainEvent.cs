using IngressoFlix.Domain.Common;

namespace IngressoFlix.Domain.Orders;

public sealed record OrderConfirmedDomainEvent(
    Guid OrderId,
    string BuyerEmail,
    IReadOnlyList<Guid> TicketIds) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

