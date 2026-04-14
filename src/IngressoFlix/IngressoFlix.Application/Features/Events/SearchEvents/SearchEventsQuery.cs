using ErrorOr;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Domain.Events;
using MediatR;

namespace IngressoFlix.Application.Features.Events.SearchEvents;

// ── Query ────────────────────────────────────────────────────────────────────
/// <summary>
/// Busca eventos com tolerância a erro de digitação via pg_trgm (PostgreSQL).
/// Ex: termo "cazinha" retorna "casinha". Similarity threshold: 0.3 (configurável).
/// </summary>
public sealed record SearchEventsQuery(string Term, int Limit = 20)
    : IRequest<ErrorOr<SearchEventsResponse>>;

// ── Response ─────────────────────────────────────────────────────────────────
public sealed record SearchEventsResponse(
    IReadOnlyList<EventSearchResult> Results,
    string Term,
    int Count);

public sealed record EventSearchResult(
    Guid Id,
    string Title,
    string Location,
    DateTime StartsAt,
    string Category,
    double Similarity);

// ── Handler ──────────────────────────────────────────────────────────────────
internal sealed class SearchEventsHandler(
    IEventRepository eventRepository,
    ICacheService cache)
    : IRequestHandler<SearchEventsQuery, ErrorOr<SearchEventsResponse>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(2);

    public async Task<ErrorOr<SearchEventsResponse>> Handle(
        SearchEventsQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Term))
            return SearchEventsErrors.TermRequired;

        var term = request.Term.Trim().ToLower();
        var cacheKey = $"events:search:{term}:{request.Limit}";

        var cached = await cache.GetAsync<SearchEventsResponse>(cacheKey, ct);
        if (cached is not null) return cached;

        var events = await eventRepository.SearchAsync(term, request.Limit, ct);

        var response = new SearchEventsResponse(
            Results: events.Select(e => new EventSearchResult(
                Id: e.Id,
                Title: e.Title,
                Location: e.Location,
                StartsAt: e.StartsAt,
                Category: e.Category.ToString(),
                Similarity: 1.0)).ToList(),
            Term: request.Term,
            Count: events.Count);

        await cache.SetAsync(cacheKey, response, CacheTtl, ct);
        return response;
    }
}

public static class SearchEventsErrors
{
    public static readonly Error TermRequired =
        Error.Validation("Search.TermRequired", "O termo de busca é obrigatório.");
}

