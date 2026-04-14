using ErrorOr;
using IngressoFlix.Domain.Common;

namespace IngressoFlix.Domain.Events;

public enum SeatStatus
{
    Available,
    Reserved,  // reserva temporária (ex: em processo de pagamento)
    Sold        // vendido — estado final
}

/// <summary>
/// Entidade Assento dentro do agregado Evento.
/// O estado do assento é controlado exclusivamente por este agregado.
/// Estratégia de concorrência: pessimistic lock (SELECT FOR UPDATE) + 
/// unique constraint (EventId + SeatNumber + Status = Sold).
/// </summary>
public sealed class Seat : Entity
{
    public Guid EventId { get; private set; }
    public string SeatNumber { get; private set; } = default!; // ex: "A1", "B5"
    public string Section { get; private set; } = default!;    // ex: "VIP", "Pista"
    public decimal Price { get; private set; }
    public SeatStatus Status { get; private set; }
    public DateTime? ReservedAt { get; private set; }
    public DateTime? SoldAt { get; private set; }

    /// <summary>
    /// Token de concorrência otimista mapeado para a coluna xmin do PostgreSQL.
    /// </summary>
    public uint RowVersion { get; private set; }

    // Para EF Core
    private Seat() { }

    internal static Seat Create(Guid eventId, string seatNumber, string section, decimal price)
        => new()
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            SeatNumber = seatNumber,
            Section = section,
            Price = price,
            Status = SeatStatus.Available
        };

    /// <summary>
    /// Reserva o assento — estado temporário enquanto pagamento é processado.
    /// </summary>
    public ErrorOr<Success> Reserve()
    {
        if (Status != SeatStatus.Available)
            return SeatErrors.NotAvailable;

        Status = SeatStatus.Reserved;
        ReservedAt = DateTime.UtcNow;
        return Result.Success;
    }

    /// <summary>
    /// Confirma a venda do assento. Só pode ser chamado após Reserve().
    /// </summary>
    public ErrorOr<Success> ConfirmSale()
    {
        if (Status != SeatStatus.Reserved)
            return SeatErrors.NotReserved;

        Status = SeatStatus.Sold;
        SoldAt = DateTime.UtcNow;
        return Result.Success;
    }

    /// <summary>
    /// Libera a reserva em caso de timeout ou falha no pagamento.
    /// </summary>
    public ErrorOr<Success> ReleaseReservation()
    {
        if (Status != SeatStatus.Reserved)
            return SeatErrors.NotReserved;

        Status = SeatStatus.Available;
        ReservedAt = null;
        return Result.Success;
    }
}

