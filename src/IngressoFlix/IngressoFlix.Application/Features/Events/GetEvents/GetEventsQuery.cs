using ErrorOr;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using MediatR;

namespace IngressoFlix.Application.Features.Events.GetEvents;

// ── Query (entrada) ──────────────────────────────────────────────────────────
public sealed record GetEventsQuery(int Page = 1, int PageSize = 20)
    : IRequest<ErrorOr<GetEventsResponse>>;

// ── Response (saída) ─────────────────────────────────────────────────────────
public sealed record GetEventsResponse(
    IReadOnlyList<EventSummary> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record EventSummary(
    Guid Id,
    string Title,
    string Location,
    DateTime StartsAt,
    string Category,
    int AvailableSeats,
    decimal MinPrice);

// ── Handler ──────────────────────────────────────────────────────────────────
internal sealed class GetEventsHandler(
    IEventRepository eventRepository,
    ICacheService cache)
    : IRequestHandler<GetEventsQuery, ErrorOr<GetEventsResponse>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    public async Task<ErrorOr<GetEventsResponse>> Handle(
        GetEventsQuery request, CancellationToken ct)
    {
        var cacheKey = $"events:list:{request.Page}:{request.PageSize}";

        // Cache-aside pattern: tenta Redis primeiro
        var cached = await cache.GetAsync<GetEventsResponse>(cacheKey, ct);
        if (cached is not null) return cached;

        var (items, total) = await eventRepository.GetPagedAsync(request.Page, request.PageSize, ct);

        var response = new GetEventsResponse(
            Items: items.Select(e => new EventSummary(
                Id: e.Id,
                Title: e.Title,
                Location: e.Location,
                StartsAt: e.StartsAt,
                Category: e.Category.ToString(),
                AvailableSeats: e.Seats.Count(s => s.Status == SeatStatus.Available),
                MinPrice: e.Seats.Count > 0 ? e.Seats.Min(s => s.Price) : 0)).ToList(),
            TotalCount: total,
            Page: request.Page,
            PageSize: request.PageSize,
            TotalPages: (int)Math.Ceiling(total / (double)request.PageSize));

        await cache.SetAsync(cacheKey, response, CacheTtl, ct);

        return response;
    }
}

