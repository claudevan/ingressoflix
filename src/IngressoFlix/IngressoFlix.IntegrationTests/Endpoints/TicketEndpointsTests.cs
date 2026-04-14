using FluentAssertions;
using IngressoFlix.Application.Features.Tickets.PurchaseTicket;
using System.Net;
using System.Net.Http.Json;

namespace IngressoFlix.IntegrationTests.Endpoints;

/// <summary>
/// Testes de integração dos endpoints de compra de ingresso.
/// Usa containers reais de PostgreSQL e Redis via Testcontainers.
/// Valida:
///   - Caminho feliz: compra bem-sucedida → 201 com QrCode
///   - Venda dupla: segundo comprador recebe 409 Conflict
///   - Idempotência: mesma chave retorna o pedido existente
///   - Dados inválidos: retorna 400
/// </summary>
public class TicketEndpointsTests(IngressoFlixWebFactory factory)
    : IntegrationEndpointTestBase(factory), IClassFixture<IngressoFlixWebFactory>
{

    // ── POST /api/v1/tickets/purchase ─────────────────────────────────────────

    [Fact]
    public async Task PurchaseTicket_WithAvailableSeat_ShouldReturn201()
    {
        // Arrange — cria evento com um assento
        var eventData = await CreateEventWithSeatAsync("Show do Iron Maiden", "Pista", 300m, 1);
        var seatId    = eventData.SeatId;
        var eventId   = eventData.EventId;

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/tickets/purchase", new
        {
            eventId,
            seatId,
            buyerEmail = "ana@test.com",
            buyerName  = "Ana Silva",
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<PurchaseTicketResponse>();
        body.Should().NotBeNull();
        body.QrCode.Should().NotBeNullOrEmpty();
        body.BuyerEmail.Should().Be("ana@test.com");
        body.SeatNumber.Should().NotBeNullOrEmpty();
        body.Price.Should().Be(300m);
    }

    [Fact]
    public async Task PurchaseTicket_SameSeatTwice_ShouldReturn409OnSecondRequest()
    {
        // Arrange
        var eventData = await CreateEventWithSeatAsync("Peça Hamlet", "VIP", 250m, 1);

        // Act — primeira compra deve funcionar
        var first = await Client.PostAsJsonAsync("/api/v1/tickets/purchase", new
        {
            eventId    = eventData.EventId,
            seatId     = eventData.SeatId,
            buyerEmail = "joao@test.com",
            buyerName  = "João",
        });

        // Segunda compra deve conflitar
        var second = await Client.PostAsJsonAsync("/api/v1/tickets/purchase", new
        {
            eventId    = eventData.EventId,
            seatId     = eventData.SeatId,
            buyerEmail = "maria@test.com",
            buyerName  = "Maria",
        });

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PurchaseTicket_WithIdempotencyKey_ShouldReturnSameResponseOnRetry()
    {
        // Arrange
        var eventData     = await CreateEventWithSeatAsync("Festival Sertanejo", "Pista", 180m, 1);
        var idempotencyKey = $"idem-{Guid.NewGuid()}";

        var payload = new
        {
            eventId    = eventData.EventId,
            seatId     = eventData.SeatId,
            buyerEmail = "carlos@test.com",
            buyerName  = "Carlos",
        };

        // Act — mesma requisição duas vezes com a mesma chave de idempotência
        var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/purchase")
        {
            Content = JsonContent.Create(payload),
            Headers = { { "Idempotency-Key", idempotencyKey } }
        };
        var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/purchase")
        {
            Content = JsonContent.Create(payload),
            Headers = { { "Idempotency-Key", idempotencyKey } }
        };

        var first  = await Client.SendAsync(firstRequest);
        var second = await Client.SendAsync(secondRequest);

        // Assert — ambas devem ter sucesso com o mesmo OrderId
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var firstBody  = await first.Content.ReadFromJsonAsync<PurchaseTicketResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<PurchaseTicketResponse>();

        firstBody!.OrderId.Should().Be(secondBody!.OrderId,
            "a segunda requisição com mesma chave deve retornar o pedido existente");
    }

    [Fact]
    public async Task PurchaseTicket_WithInvalidEmail_ShouldReturn400()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/tickets/purchase", new
        {
            eventId    = Guid.NewGuid(),
            seatId     = Guid.NewGuid(),
            buyerEmail = "email-invalido",
            buyerName  = "Test",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PurchaseTicket_WithNonExistentSeat_ShouldReturn404()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/tickets/purchase", new
        {
            eventId    = Guid.NewGuid(),
            seatId     = Guid.NewGuid(),
            buyerEmail = "test@test.com",
            buyerName  = "Test User",
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}

