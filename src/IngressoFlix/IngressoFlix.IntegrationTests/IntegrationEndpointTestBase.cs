using IngressoFlix.Application.Features.Events.CreateEvent;
using System.Net.Http.Json;

namespace IngressoFlix.IntegrationTests;

public abstract class IntegrationEndpointTestBase(
    IngressoFlixWebFactory factory) : IAsyncLifetime
{
    protected HttpClient Client { get; } = factory.Client;

    public virtual async Task InitializeAsync()
    {
        await IntegrationTestDatabaseCleaner.ResetAsync(factory.Services);
    }

    public virtual Task DisposeAsync() => Task.CompletedTask;

    protected async Task<CreateEventResponse> CreateEventAsync(
        string title,
        string section,
        decimal price,
        int seatCount = 2)
    {
        var seats = Enumerable.Range(1, seatCount)
            .Select(i => new { seatNumber = $"A{i}", section, price })
            .ToArray();

        var payload = new
        {
            title,
            description = $"Descrição de {title}",
            location = "São Paulo, SP",
            startsAt = DateTime.UtcNow.AddDays(30).ToString("O"),
            endsAt = DateTime.UtcNow.AddDays(30).AddHours(3).ToString("O"),
            category = "Show",
            seats
        };

        var response = await Client.PostAsJsonAsync("/api/v1/events", payload);
        response.EnsureSuccessStatusCode();

        var created = await response.Content.ReadFromJsonAsync<CreateEventResponse>();
        return created ?? throw new InvalidOperationException("Resposta de criação de evento inválida.");
    }

    protected async Task<(Guid EventId, Guid SeatId)> CreateEventWithSeatAsync(
        string title,
        string section,
        decimal price,
        int seatCount = 1)
    {
        var created = await CreateEventAsync(title, section, price, seatCount);
        var detail = await Client.GetAsync($"/api/v1/events/{created.Id}");
        detail.EnsureSuccessStatusCode();

        var detailBody = await detail.Content.ReadFromJsonAsync<EventDetailDto>();
        var seatId = detailBody?.Seats.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("Evento criado sem assentos retornados no detalhe.");

        return (created.Id, seatId);
    }

    private sealed record EventDetailDto(Guid Id, IReadOnlyList<SeatDto> Seats);
    private sealed record SeatDto(Guid Id);
}

