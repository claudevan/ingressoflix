using FluentAssertions;
using IngressoFlix.Domain.Events;

namespace IngressoFlix.UnitTests.Domain;

/// <summary>
/// Testa a máquina de estados do Assento.
/// Transições válidas: Available → Reserved → Sold
///                     Reserved → Available (liberação)
/// </summary>
public class SeatStateTests
{
    [Fact]
    public void Reserve_WhenAvailable_ShouldSucceed()
    {
        var seat = CreateAvailableSeat();

        var result = seat.Reserve();

        result.IsError.Should().BeFalse();
        seat.Status.Should().Be(SeatStatus.Reserved);
        seat.ReservedAt.Should().NotBeNull();
        seat.SoldAt.Should().BeNull();
    }

    [Fact]
    public void Reserve_WhenAlreadyReserved_ShouldReturnConflict()
    {
        var seat = CreateAvailableSeat();
        seat.Reserve();

        var result = seat.Reserve();

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Seat.NotAvailable");
    }

    [Fact]
    public void Reserve_WhenSold_ShouldReturnConflict()
    {
        var seat = CreateAvailableSeat();
        seat.Reserve();
        seat.ConfirmSale();

        var result = seat.Reserve();

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Seat.NotAvailable");
    }

    [Fact]
    public void ConfirmSale_AfterReserve_ShouldSucceed()
    {
        var seat = CreateAvailableSeat();
        seat.Reserve();

        var result = seat.ConfirmSale();

        result.IsError.Should().BeFalse();
        seat.Status.Should().Be(SeatStatus.Sold);
        seat.SoldAt.Should().NotBeNull();
    }

    [Fact]
    public void ConfirmSale_WithoutReserve_ShouldReturnError()
    {
        var seat = CreateAvailableSeat();

        var result = seat.ConfirmSale();

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Seat.NotReserved");
    }

    [Fact]
    public void ReleaseReservation_AfterReserve_ShouldBecomeAvailable()
    {
        var seat = CreateAvailableSeat();
        seat.Reserve();

        var result = seat.ReleaseReservation();

        result.IsError.Should().BeFalse();
        seat.Status.Should().Be(SeatStatus.Available);
        seat.ReservedAt.Should().BeNull();
    }

    [Fact]
    public void ReleaseReservation_WhenAvailable_ShouldReturnError()
    {
        var seat = CreateAvailableSeat();

        var result = seat.ReleaseReservation();

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Seat.NotReserved");
    }

    // ── Helper ────────────────────────────────────────────────────────────────
    private static Seat CreateAvailableSeat()
    {
        var eventResult = Event.Create(
            "Show Teste", "desc", "local",
            DateTime.UtcNow.AddDays(30),
            DateTime.UtcNow.AddDays(30).AddHours(2),
            EventCategory.Show);

        eventResult.Value.AddSeat("A1", "VIP", 200m);
        return eventResult.Value.Seats[0];
    }
}

