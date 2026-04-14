using FluentAssertions;
using IngressoFlix.Application.Features.Events.CreateEvent;
using IngressoFlix.Application.Features.Events.GetEvents;
using IngressoFlix.Application.Features.Events.SearchEvents;
using System.Net;
using System.Net.Http.Json;

namespace IngressoFlix.IntegrationTests.Endpoints;

/// <summary>
/// Testes de integração dos endpoints de eventos.
/// Usa containers reais de PostgreSQL (com pg_trgm) e Redis via Testcontainers.
/// </summary>
public class EventEndpointsTests(IngressoFlixWebFactory factory)
    : IntegrationEndpointTestBase(factory), IClassFixture<IngressoFlixWebFactory>
{

    // ── GET /api/v1/events ────────────────────────────────────────────────────

    [Fact]
    public async Task GetEvents_EmptyDatabase_ShouldReturn200WithEmptyList()
    {
        var response = await Client.GetAsync("/api/v1/events?page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetEventsResponse>();
        body.Should().NotBeNull();
        body.Items.Should().NotBeNull();
        body.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task GetEvents_AfterCreation_ShouldReturnCreatedEvent()
    {
        // Arrange — cria um evento
        await CreateEventAsync("Show do Metallica", "Pista", 150m);

        // Act
        var response = await Client.GetAsync("/api/v1/events?page=1&pageSize=20");
        var body     = await response.Content.ReadFromJsonAsync<GetEventsResponse>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body!.Items.Should().Contain(e => e.Title == "Show do Metallica");
    }

    [Fact]
    public async Task GetEvents_ShouldReturn200WithinLatencyThreshold()
    {
        // Cria dados de teste
        await CreateEventAsync("Evento Perf", "Pista", 100m);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await Client.GetAsync("/api/v1/events?page=1&pageSize=20");
        sw.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        sw.ElapsedMilliseconds.Should().BeLessThan(500,
            "a listagem de eventos deve responder em menos de 500ms");
    }

    // ── GET /api/v1/events/{id} ───────────────────────────────────────────────

    [Fact]
    public async Task GetEventById_WithValidId_ShouldReturn200()
    {
        var createResponse = await CreateEventAsync("Teatro Hamlet", "VIP", 300m);
        var id = createResponse.Id;

        var response = await Client.GetAsync($"/api/v1/events/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetEventById_WithInvalidId_ShouldReturn404()
    {
        var response = await Client.GetAsync($"/api/v1/events/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── GET /api/v1/events/search ─────────────────────────────────────────────

    [Fact]
    public async Task SearchEvents_WithFuzzyTerm_ShouldFindEvent()
    {
        // Cria evento com título conhecido
        await CreateEventAsync("Festival de Jazz ao Vivo", "Pista", 80m);

        // Busca com erro de digitação — "jaz" em vez de "jazz"
        var response = await Client.GetAsync("/api/v1/events/search?term=jaz&limit=10");
        var body     = await response.Content.ReadFromJsonAsync<SearchEventsResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body!.Results.Should().Contain(r =>
            r.Title.Contains("Jazz", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SearchEvents_WithEmptyTerm_ShouldReturn400()
    {
        var response = await Client.GetAsync("/api/v1/events/search?term=&limit=10");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── POST /api/v1/events ───────────────────────────────────────────────────

    [Fact]
    public async Task CreateEvent_WithValidData_ShouldReturn201()
    {
        var result = await CreateEventAsync("Rock in Rio", "Pista", 250m);
        result.Id.Should().NotBeEmpty();
        result.TotalSeats.Should().Be(2);
    }

    [Fact]
    public async Task CreateEvent_WithInvalidCategory_ShouldReturn400()
    {
        var payload = new
        {
            title       = "Evento Inválido",
            description = "desc",
            location    = "SP",
            startsAt    = DateTime.UtcNow.AddDays(10),
            endsAt      = DateTime.UtcNow.AddDays(10).AddHours(2),
            category    = "INVALIDA",
            seats       = new[] { new { seatNumber = "A1", section = "VIP", price = 100m } }
        };

        var response = await Client.PostAsJsonAsync("/api/v1/events", payload);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}

