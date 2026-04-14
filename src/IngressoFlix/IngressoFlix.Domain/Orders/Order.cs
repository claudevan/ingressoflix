using ErrorOr;
using IngressoFlix.Domain.Common;
using IngressoFlix.Domain.Events;

namespace IngressoFlix.Domain.Orders;

public enum OrderStatus
{
    Pending,
    Confirmed,
    Cancelled
}

/// <summary>
/// Aggregate root de Pedido. 
/// Um pedido contém um ou mais ingressos (tickets).
/// Regra: um pedido só pode ser confirmado se todos os assentos foram reservados com sucesso.
/// </summary>
public sealed class Order : AggregateRoot
{
    private readonly List<Ticket> _tickets = [];

    public string BuyerEmail { get; private set; } = default!;
    public string BuyerName { get; private set; } = default!;
    public OrderStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }
    public string? IdempotencyKey { get; private set; }

    public IReadOnlyList<Ticket> Tickets => _tickets.AsReadOnly();

    private Order() { }

    public static ErrorOr<Order> Create(
        string buyerEmail,
        string buyerName,
        string? idempotencyKey = null)
    {
        if (string.IsNullOrWhiteSpace(buyerEmail))
            return OrderErrors.BuyerEmailRequired;

        if (string.IsNullOrWhiteSpace(buyerName))
            return OrderErrors.BuyerNameRequired;

        return new Order
        {
            Id = Guid.NewGuid(),
            BuyerEmail = buyerEmail,
            BuyerName = buyerName,
            Status = OrderStatus.Pending,
            TotalAmount = 0,
            CreatedAt = DateTime.UtcNow,
            IdempotencyKey = idempotencyKey
        };
    }

    public ErrorOr<Ticket> AddTicket(Seat seat)
    {
        if (Status != OrderStatus.Pending)
            return OrderErrors.OrderNotPending;

        var ticket = Ticket.Create(Id, seat);
        if (ticket.IsError) return ticket.Errors;

        _tickets.Add(ticket.Value);
        TotalAmount += seat.Price;
        return ticket.Value;
    }

    public ErrorOr<Success> Confirm()
    {
        if (Status != OrderStatus.Pending)
            return OrderErrors.OrderNotPending;

        if (_tickets.Count == 0)
            return OrderErrors.NoTickets;

        Status = OrderStatus.Confirmed;
        ConfirmedAt = DateTime.UtcNow;

        RaiseDomainEvent(new OrderConfirmedDomainEvent(Id, BuyerEmail, _tickets.Select(t => t.Id).ToList()));

        return Result.Success;
    }

    public ErrorOr<Success> Cancel()
    {
        if (Status == OrderStatus.Cancelled)
            return OrderErrors.AlreadyCancelled;

        Status = OrderStatus.Cancelled;
        return Result.Success;
    }
}

