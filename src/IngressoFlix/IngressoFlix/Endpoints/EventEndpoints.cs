using ErrorOr;
using IngressoFlix.Application.Features.Events.CreateEvent;
using IngressoFlix.Application.Features.Events.GetEventById;
using IngressoFlix.Application.Features.Events.GetEvents;
using IngressoFlix.Application.Features.Events.SearchEvents;
using IngressoFlix.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IngressoFlix.Endpoints;

public static class EventEndpoints
{
    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/events")
            .WithTags("Eventos");

        // GET /api/v1/events?page=1&pageSize=20
        group.MapGet("/", async (
            [FromQuery] int page,
            [FromQuery] int pageSize,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(
                new GetEventsQuery(
                    Page: page > 0 ? page : 1,
                    PageSize: pageSize is > 0 and <= 100 ? pageSize : 20), ct);
            return result.ToApiResult();
        })
        .WithName("GetEvents")
        .WithSummary("Lista eventos com paginação")
        .Produces<GetEventsResponse>()
        .ProducesProblem(400);

        // GET /api/v1/events/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetEventByIdQuery(id), ct);
            return result.ToApiResult();
        })
        .WithName("GetEventById")
        .WithSummary("Retorna detalhes de um evento com todos os assentos")
        .Produces<EventDetailResponse>()
        .ProducesProblem(404);

        // GET /api/v1/events/search?term=show&limit=20
        group.MapGet("/search", async (
            [FromQuery] string term,
            [FromQuery] int limit,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(
                new SearchEventsQuery(term, limit > 0 ? limit : 20), ct);
            return result.ToApiResult();
        })
        .WithName("SearchEvents")
        .WithSummary("Busca eventos com fuzzy search (tolerante a erros de digitação)")
        .Produces<SearchEventsResponse>()
        .ProducesProblem(400);

        // POST /api/v1/events
        group.MapPost("/", async (
            [FromBody] CreateEventRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new CreateEventCommand(
                request.Title,
                request.Description,
                request.Location,
                request.StartsAt,
                request.EndsAt,
                request.Category,
                request.ImageUrl,
                request.Seats.Select(s => new CreateSeatDto(s.SeatNumber, s.Section, s.Price)).ToList());

            var result = await sender.Send(command, ct);
            return result.ToCreatedResult($"/api/v1/events/{result.Value?.Id}");
        })
        .WithName("CreateEvent")
        .WithSummary("Cria um novo evento com assentos")
        .Produces<CreateEventResponse>(201)
        .ProducesValidationProblem()
        .ProducesProblem(409);

        return app;
    }
}

// ── Contratos de entrada ──────────────────────────────────────────────────────
public sealed record CreateEventRequest(
    string Title,
    string Description,
    string Location,
    DateTime StartsAt,
    DateTime EndsAt,
    string Category,
    string? ImageUrl,
    IReadOnlyList<CreateSeatRequest> Seats);

public sealed record CreateSeatRequest(
    string SeatNumber,
    string Section,
    decimal Price);

