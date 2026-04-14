using ErrorOr;
using FluentValidation;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using IngressoFlix.Domain.Orders;
using MediatR;

namespace IngressoFlix.Application.Features.Tickets.PurchaseTicket;

// ── Command ──────────────────────────────────────────────────────────────────
/// <summary>
/// Comando de compra de ingresso.
/// Utiliza IdempotencyKey para evitar compras duplicadas em retentativas.
/// Estratégia de concorrência: pessimistic lock via SELECT FOR UPDATE no assento.
/// </summary>
public sealed record PurchaseTicketCommand(
    Guid EventId,
    Guid SeatId,
    string BuyerEmail,
    string BuyerName,
    string? IdempotencyKey = null)
    : IRequest<ErrorOr<PurchaseTicketResponse>>;

// ── Response ─────────────────────────────────────────────────────────────────
public sealed record PurchaseTicketResponse(
    Guid OrderId,
    Guid TicketId,
    string QrCode,
    string SeatNumber,
    string Section,
    decimal Price,
    string BuyerEmail,
    DateTime IssuedAt);

// ── Validator ────────────────────────────────────────────────────────────────
public sealed class PurchaseTicketValidator : AbstractValidator<PurchaseTicketCommand>
{
    public PurchaseTicketValidator()
    {
        RuleFor(x => x.EventId).NotEmpty();
        RuleFor(x => x.SeatId).NotEmpty();
        RuleFor(x => x.BuyerEmail).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.BuyerName).NotEmpty().MaximumLength(200);
    }
}

// ── Handler ──────────────────────────────────────────────────────────────────
internal sealed class PurchaseTicketHandler(
    IOrderRepository orderRepository,
    ISeatRepository seatRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<PurchaseTicketCommand, ErrorOr<PurchaseTicketResponse>>
{
    public async Task<ErrorOr<PurchaseTicketResponse>> Handle(
        PurchaseTicketCommand request, CancellationToken ct)
    {
        // ── 1. Idempotência: verifica se já existe pedido com esta chave ──────
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existing = await orderRepository.GetByIdempotencyKeyAsync(request.IdempotencyKey, ct);
            if (existing is not null)
            {
                var existingTicket = existing.Tickets.FirstOrDefault();
                if (existingTicket is null) return OrderErrors.DuplicateRequest;

                return new PurchaseTicketResponse(
                    OrderId: existing.Id,
                    TicketId: existingTicket.Id,
                    QrCode: existingTicket.QrCode ?? "",
                    SeatNumber: existingTicket.SeatNumber,
                    Section: existingTicket.Section,
                    Price: existingTicket.Price,
                    BuyerEmail: existing.BuyerEmail,
                    IssuedAt: existingTicket.IssuedAt);
            }
        }

        // ── 2. Inicia transação para garantir atomicidade ──────────────────────
        await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // ── 3. Pessimistic lock no assento (SELECT FOR UPDATE) ─────────────
            //    Garante que nenhuma outra transação concorrente possa reservar 
            //    o mesmo assento simultaneamente.
            var seat = await seatRepository.GetByIdWithLockAsync(request.SeatId, ct);

            if (seat is null)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return SeatErrors.NotFound;
            }
            if (seat.EventId != request.EventId)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return SeatErrors.NotFound;
            }

            // ── 4. Tenta reservar o assento ───────────────────────────────────
            var reserveResult = seat.Reserve();
            if (reserveResult.IsError)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return reserveResult.Errors;
            }

            // ── 5. Cria o pedido ──────────────────────────────────────────────
            var orderResult = Order.Create(request.BuyerEmail, request.BuyerName, request.IdempotencyKey);
            if (orderResult.IsError)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return orderResult.Errors;
            }

            var order = orderResult.Value;

            // ── 6. Confirma venda do assento ──────────────────────────────────
            var confirmResult = seat.ConfirmSale();
            if (confirmResult.IsError)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return confirmResult.Errors;
            }

            // ── 7. Adiciona ingresso ao pedido ────────────────────────────────
            var ticketResult = order.AddTicket(seat);
            if (ticketResult.IsError)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return ticketResult.Errors;
            }

            // ── 8. Confirma pedido ────────────────────────────────────────────
            var confirmOrder = order.Confirm();
            if (confirmOrder.IsError)
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                return confirmOrder.Errors;
            }

            // ── 9. Persiste as mudanças ───────────────────────────────────────
            await seatRepository.UpdateAsync(seat, ct);
            await orderRepository.AddAsync(order, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await unitOfWork.CommitTransactionAsync(ct);

            var ticket = order.Tickets[0];

            return new PurchaseTicketResponse(
                OrderId: order.Id,
                TicketId: ticket.Id,
                QrCode: ticket.QrCode ?? "",
                SeatNumber: ticket.SeatNumber,
                Section: ticket.Section,
                Price: ticket.Price,
                BuyerEmail: order.BuyerEmail,
                IssuedAt: ticket.IssuedAt);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}

