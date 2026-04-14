using ErrorOr;
using FluentValidation;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using MediatR;

namespace IngressoFlix.Application.Features.Events.CreateEvent;

// ── Command ──────────────────────────────────────────────────────────────────
public sealed record CreateEventCommand(
    string Title,
    string Description,
    string Location,
    DateTime StartsAt,
    DateTime EndsAt,
    string Category,
    string? ImageUrl,
    IReadOnlyList<CreateSeatDto> Seats)
    : IRequest<ErrorOr<CreateEventResponse>>;

public sealed record CreateSeatDto(
    string SeatNumber,
    string Section,
    decimal Price);

// ── Response ─────────────────────────────────────────────────────────────────
public sealed record CreateEventResponse(
    Guid Id,
    string Title,
    int TotalSeats);

// ── Validator ────────────────────────────────────────────────────────────────
public sealed class CreateEventValidator : AbstractValidator<CreateEventCommand>
{
    public CreateEventValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Location).NotEmpty().MaximumLength(300);
        RuleFor(x => x.StartsAt).GreaterThan(DateTime.UtcNow).WithMessage("A data de início deve ser no futuro.");
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt).WithMessage("A data de término deve ser após a data de início.");
        RuleFor(x => x.Category).NotEmpty().Must(c => Enum.TryParse<EventCategory>(c, true, out _))
            .WithMessage("Categoria inválida. Valores aceitos: Show, Theater, Comedy, Sports, Other.");
        RuleFor(x => x.Seats).NotEmpty().WithMessage("Ao menos um assento deve ser informado.");
        RuleForEach(x => x.Seats).ChildRules(seat =>
        {
            seat.RuleFor(s => s.SeatNumber).NotEmpty().MaximumLength(10);
            seat.RuleFor(s => s.Section).NotEmpty().MaximumLength(50);
            seat.RuleFor(s => s.Price).GreaterThan(0).WithMessage("O preço deve ser maior que zero.");
        });
    }
}

// ── Handler ──────────────────────────────────────────────────────────────────
internal sealed class CreateEventHandler(
    IEventRepository eventRepository,
    ICacheService cache,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateEventCommand, ErrorOr<CreateEventResponse>>
{
    public async Task<ErrorOr<CreateEventResponse>> Handle(
        CreateEventCommand request, CancellationToken ct)
    {
        if (!Enum.TryParse<EventCategory>(request.Category, true, out var category))
            return EventErrors.NotFound; // validator already handles this

        var eventResult = Event.Create(
            request.Title,
            request.Description,
            request.Location,
            request.StartsAt,
            request.EndsAt,
            category,
            request.ImageUrl);

        if (eventResult.IsError) return eventResult.Errors;

        var @event = eventResult.Value;

        foreach (var seatDto in request.Seats)
        {
            var seatResult = @event.AddSeat(seatDto.SeatNumber, seatDto.Section, seatDto.Price);
            if (seatResult.IsError) return seatResult.Errors;
        }

        await eventRepository.AddAsync(@event, ct);
        await unitOfWork.SaveChangesAsync(ct);

        // Invalida cache de listagem
        await cache.RemoveByPrefixAsync("events:list:", ct);

        return new CreateEventResponse(@event.Id, @event.Title, @event.Seats.Count);
    }
}

