using Bogus;
using FluentAssertions;
using IngressoFlix.Domain.Events;

namespace IngressoFlix.UnitTests.Domain;

/// <summary>
/// Testa as invariantes do agregado Event.
/// Regra: factory method Create() deve rejeitar dados inválidos.
/// </summary>
public class EventAggregateTests
{
    private static readonly Faker Faker = new("pt_BR");

    // ── Factory method ────────────────────────────────────────────────────────

    [Fact]
    public void Create_WithValidData_ShouldSucceed()
    {
        var result = Event.Create(
            title: "Show do Metallica",
            description: "Turn the page",
            location: "Allianz Parque, SP",
            startsAt: DateTime.UtcNow.AddDays(30),
            endsAt: DateTime.UtcNow.AddDays(30).AddHours(3),
            category: EventCategory.Show);

        result.IsError.Should().BeFalse();
        result.Value.Title.Should().Be("Show do Metallica");
        result.Value.IsActive.Should().BeTrue();
        result.Value.Seats.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_WithEmptyTitle_ShouldReturnError(string? title)
    {
        var result = Event.Create(
            title: title!,
            description: "desc",
            location: "local",
            startsAt: DateTime.UtcNow.AddDays(1),
            endsAt: DateTime.UtcNow.AddDays(1).AddHours(2),
            category: EventCategory.Show);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Event.TitleRequired");
    }

    [Fact]
    public void Create_WithStartDateInPast_ShouldReturnError()
    {
        var result = Event.Create(
            title: "Evento Passado",
            description: "desc",
            location: "local",
            startsAt: DateTime.UtcNow.AddDays(-1),
            endsAt: DateTime.UtcNow.AddDays(1),
            category: EventCategory.Show);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Event.StartDateMustBeFuture");
    }

    [Fact]
    public void Create_WithEndBeforeStart_ShouldReturnError()
    {
        var start = DateTime.UtcNow.AddDays(5);
        var result = Event.Create(
            title: "Evento",
            description: "desc",
            location: "local",
            startsAt: start,
            endsAt: start.AddHours(-1),
            category: EventCategory.Show);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Event.EndDateMustBeAfterStart");
    }

    // ── AddSeat ───────────────────────────────────────────────────────────────

    [Fact]
    public void AddSeat_WithValidData_ShouldAddToCollection()
    {
        var @event = CreateValidEvent();

        var result = @event.AddSeat("A1", "VIP", 350.00m);

        result.IsError.Should().BeFalse();
        @event.Seats.Should().HaveCount(1);
        @event.Seats[0].SeatNumber.Should().Be("A1");
        @event.Seats[0].Status.Should().Be(SeatStatus.Available);
        @event.Seats[0].Price.Should().Be(350.00m);
    }

    [Fact]
    public void AddSeat_Duplicate_ShouldReturnConflictError()
    {
        var @event = CreateValidEvent();
        @event.AddSeat("A1", "VIP", 350.00m);

        var duplicate = @event.AddSeat("A1", "VIP", 350.00m);

        duplicate.IsError.Should().BeTrue();
        duplicate.FirstError.Code.Should().Be("Event.SeatAlreadyExists");
    }

    [Fact]
    public void AddSeat_SameNumberDifferentSection_ShouldSucceed()
    {
        var @event = CreateValidEvent();
        @event.AddSeat("A1", "VIP", 350.00m);

        var result = @event.AddSeat("A1", "Pista", 150.00m);

        result.IsError.Should().BeFalse();
        @event.Seats.Should().HaveCount(2);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static Event CreateValidEvent()
    {
        var result = Event.Create(
            title: Faker.Music.Genre() + " " + Faker.Company.CompanyName(),
            description: Faker.Lorem.Sentence(),
            location: Faker.Address.City(),
            startsAt: DateTime.UtcNow.AddDays(30),
            endsAt: DateTime.UtcNow.AddDays(30).AddHours(3),
            category: EventCategory.Show);

        return result.Value;
    }
}

