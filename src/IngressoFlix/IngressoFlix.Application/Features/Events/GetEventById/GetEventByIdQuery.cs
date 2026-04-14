using ErrorOr;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using MediatR;

namespace IngressoFlix.Application.Features.Events.GetEventById;

// ── Query ────────────────────────────────────────────────────────────────────
public sealed record GetEventByIdQuery(Guid EventId)
    : IRequest<ErrorOr<EventDetailResponse>>;

// ── Response ─────────────────────────────────────────────────────────────────
public sealed record EventDetailResponse(
    Guid Id,
    string Title,
    string Description,
    string Location,
    DateTime StartsAt,
    DateTime EndsAt,
    string Category,
    string? ImageUrl,
    IReadOnlyList<SeatInfo> Seats);

public sealed record SeatInfo(
    Guid Id,
    string SeatNumber,
    string Section,
    decimal Price,
    string Status);

// ── Handler ──────────────────────────────────────────────────────────────────
internal sealed class GetEventByIdHandler(
    IEventRepository eventRepository,
    ICacheService cache)
    : IRequestHandler<GetEventByIdQuery, ErrorOr<EventDetailResponse>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    public async Task<ErrorOr<EventDetailResponse>> Handle(
        GetEventByIdQuery request, CancellationToken ct)
    {
        var cacheKey = $"events:detail:{request.EventId}";

        var cached = await cache.GetAsync<EventDetailResponse>(cacheKey, ct);
        if (cached is not null) return cached;

        var @event = await eventRepository.GetByIdAsync(request.EventId, ct);
        if (@event is null) return EventErrors.NotFound;

        var response = Map(@event);
        await cache.SetAsync(cacheKey, response, CacheTtl, ct);
        return response;
    }

    private static EventDetailResponse Map(Event e) => new(
        Id: e.Id,
        Title: e.Title,
        Description: e.Description,
        Location: e.Location,
        StartsAt: e.StartsAt,
        EndsAt: e.EndsAt,
        Category: e.Category.ToString(),
        ImageUrl: e.ImageUrl,
        Seats: e.Seats.Select(s => new SeatInfo(
            Id: s.Id,
            SeatNumber: s.SeatNumber,
            Section: s.Section,
            Price: s.Price,
            Status: s.Status.ToString())).ToList());
}

