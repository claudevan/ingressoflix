using IngressoFlix.Application.Features.Tickets.PurchaseTicket;
using IngressoFlix.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IngressoFlix.Endpoints;

public static class TicketEndpoints
{
    public static IEndpointRouteBuilder MapTicketEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/tickets")
            .WithTags("Ingressos");

        // POST /api/v1/tickets/purchase
        group.MapPost("/purchase", async (
            [FromBody] PurchaseTicketRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new PurchaseTicketCommand(
                EventId: request.EventId,
                SeatId: request.SeatId,
                BuyerEmail: request.BuyerEmail,
                BuyerName: request.BuyerName,
                IdempotencyKey: idempotencyKey);

            var result = await sender.Send(command, ct);
            return result.ToCreatedResult($"/api/v1/tickets/{result.Value?.TicketId}");
        })
        .WithName("PurchaseTicket")
        .WithSummary("Compra um ingresso para um assento específico")
        .WithDescription("""
            Estratégia de concorrência:
            - Pessimistic lock (SELECT FOR UPDATE) no assento garante que 
              apenas uma transação por vez pode reservar o mesmo assento.
            - Unique constraint na tabela tickets previne duplicatas em nível de BD.
            - Cabeçalho Idempotency-Key garante idempotência em retentativas.
            """)
        .Produces<PurchaseTicketResponse>(201)
        .ProducesValidationProblem()
        .ProducesProblem(409)   // assento não disponível
        .ProducesProblem(404);  // assento/evento não encontrado

        return app;
    }
}

public sealed record PurchaseTicketRequest(
    Guid EventId,
    Guid SeatId,
    string BuyerEmail,
    string BuyerName);

