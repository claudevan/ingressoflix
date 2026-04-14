using ErrorOr;
using IngressoFlix.Domain.Common;
using IngressoFlix.Domain.Events;

namespace IngressoFlix.Domain.Orders;

public enum TicketStatus
{
    Active,
    Cancelled
}

/// <summary>
/// Entidade Ingresso. Representa a posse de um assento por um comprador.
/// Pertence ao agregado Order.
/// </summary>
public sealed class Ticket : Entity
{
    public Guid OrderId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid SeatId { get; private set; }
    public string SeatNumber { get; private set; } = default!;
    public string Section { get; private set; } = default!;
    public decimal Price { get; private set; }
    public TicketStatus Status { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public string? QrCode { get; private set; }

    private Ticket() { }

    internal static ErrorOr<Ticket> Create(Guid orderId, Seat seat)
    {
        if (seat.Status != SeatStatus.Sold && seat.Status != SeatStatus.Reserved)
            return SeatErrors.NotAvailable;

        return new Ticket
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            EventId = seat.EventId,
            SeatId = seat.Id,
            SeatNumber = seat.SeatNumber,
            Section = seat.Section,
            Price = seat.Price,
            Status = TicketStatus.Active,
            IssuedAt = DateTime.UtcNow,
            QrCode = $"TKT-{Guid.NewGuid():N}"[..16].ToUpper()
        };
    }

    public void Cancel() => Status = TicketStatus.Cancelled;
}

