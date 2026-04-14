using FluentAssertions;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Application.Features.Tickets.PurchaseTicket;
using IngressoFlix.Domain.Events;
using IngressoFlix.Domain.Orders;
using NSubstitute;

namespace IngressoFlix.UnitTests.Application;

/// <summary>
/// Testa o fluxo completo de compra de ingresso.
/// Valida:
/// - Caminho feliz: seat disponível → pedido confirmado
/// - Seat já vendido → retorna 409 Conflict
/// - Idempotência: segunda chamada com mesma chave retorna o pedido existente
/// </summary>
public class PurchaseTicketHandlerTests
{
    private readonly IOrderRepository _orderRepo = Substitute.For<IOrderRepository>();
    private readonly ISeatRepository _seatRepo = Substitute.For<ISeatRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly PurchaseTicketHandler _handler;

    public PurchaseTicketHandlerTests()
    {
        _handler = new PurchaseTicketHandler(_orderRepo, _seatRepo, _uow);
    }

    [Fact]
    public async Task Handle_WithAvailableSeat_ShouldReturnConfirmedTicket()
    {
        // Arrange
        var seat = CreateSeat(SeatStatus.Available);

        _seatRepo.GetByIdWithLockAsync(seat.Id, Arg.Any<CancellationToken>()).Returns(seat);
        _orderRepo.AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>())
            .Returns(args => (Order)args[0]);

        var command = new PurchaseTicketCommand(
            EventId:    seat.EventId,   // usa o EventId real do assento
            SeatId:     seat.Id,
            BuyerEmail: "joao@test.com",
            BuyerName:  "João Silva");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsError.Should().BeFalse();
        result.Value.BuyerEmail.Should().Be("joao@test.com");
        result.Value.QrCode.Should().NotBeNullOrEmpty();
        result.Value.SeatNumber.Should().Be(seat.SeatNumber);

        await _uow.Received(1).BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _uow.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithReservedSeat_ShouldReturnConflictError()
    {
        // Arrange
        var seat = CreateSeat(SeatStatus.Reserved);

        _seatRepo.GetByIdWithLockAsync(seat.Id, Arg.Any<CancellationToken>()).Returns(seat);

        var command = new PurchaseTicketCommand(seat.EventId, seat.Id, "test@test.com", "Test");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Seat.NotAvailable");

        // Transação deve ser revertida
        await _uow.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithIdempotencyKey_ExistingOrder_ShouldReturnExistingData()
    {
        // Arrange
        var idempotencyKey = "key-123";
        var existingOrder  = BuildExistingOrder(idempotencyKey);

        _orderRepo.GetByIdempotencyKeyAsync(idempotencyKey, Arg.Any<CancellationToken>())
            .Returns(existingOrder);

        var command = new PurchaseTicketCommand(
            Guid.NewGuid(), Guid.NewGuid(), "test@test.com", "Test", idempotencyKey);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert — retorna dado existente sem criar novo pedido
        result.IsError.Should().BeFalse();
        result.Value.OrderId.Should().Be(existingOrder.Id);

        // Repositório de seat NÃO deve ser consultado
        await _seatRepo.DidNotReceive()
            .GetByIdWithLockAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SeatNotFound_ShouldReturnNotFoundError()
    {
        // Arrange
        _seatRepo.GetByIdWithLockAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Seat?)null);

        var command = new PurchaseTicketCommand(
            Guid.NewGuid(), Guid.NewGuid(), "test@test.com", "Test");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsError.Should().BeTrue();
        result.FirstError.Type.Should().Be(ErrorOr.ErrorType.NotFound);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static Seat CreateSeat(SeatStatus status)
    {
        var @event = Event.Create(
            "Test Event", "desc", "local",
            DateTime.UtcNow.AddDays(10),
            DateTime.UtcNow.AddDays(10).AddHours(2),
            EventCategory.Show).Value;

        @event.AddSeat("A1", "VIP", 200m);
        var seat = @event.Seats[0];

        if (status == SeatStatus.Reserved) seat.Reserve();
        else if (status == SeatStatus.Sold) { seat.Reserve(); seat.ConfirmSale(); }

        return seat;
    }

    private static Order BuildExistingOrder(string idempotencyKey)
    {
        var seat = CreateSeat(SeatStatus.Available);
        seat.Reserve();
        seat.ConfirmSale();

        var order = Order.Create("existing@test.com", "Existing User", idempotencyKey).Value;
        order.AddTicket(seat);
        order.Confirm();
        return order;
    }
}

