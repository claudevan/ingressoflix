using FluentAssertions;
using IngressoFlix.Application.Abstractions;
using IngressoFlix.Application.Features.Events.GetEvents;
using IngressoFlix.Domain.Events;
using NSubstitute;

namespace IngressoFlix.UnitTests.Application;

/// <summary>
/// Testa o handler GetEventsHandler isolado, mockando repositório e cache.
/// Valida:
/// - Cache hit: não chama o repositório
/// - Cache miss: chama o repositório e popula o cache
/// </summary>
public class GetEventsHandlerTests
{
    private readonly IEventRepository _repository = Substitute.For<IEventRepository>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly GetEventsHandler _handler;

    public GetEventsHandlerTests()
    {
        _handler = new GetEventsHandler(_repository, _cache);
    }

    [Fact]
    public async Task Handle_CacheHit_ShouldReturnCachedValueWithoutCallingRepository()
    {
        // Arrange
        var cachedResponse = new GetEventsResponse(
            Items: [],
            TotalCount: 0,
            Page: 1,
            PageSize: 20,
            TotalPages: 0);

        _cache.GetAsync<GetEventsResponse>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(cachedResponse);

        // Act
        var result = await _handler.Handle(new GetEventsQuery(1, 20), CancellationToken.None);

        // Assert
        result.IsError.Should().BeFalse();
        result.Value.Should().Be(cachedResponse);

        // Repositório NÃO deve ser chamado (cache hit)
        await _repository.DidNotReceive().GetPagedAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CacheMiss_ShouldCallRepositoryAndPopulateCache()
    {
        // Arrange
        _cache.GetAsync<GetEventsResponse>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((GetEventsResponse?)null);

        var events = BuildSampleEvents(3);
        _repository.GetPagedAsync(1, 20, Arg.Any<CancellationToken>())
            .Returns((events, 3));

        // Act
        var result = await _handler.Handle(new GetEventsQuery(1, 20), CancellationToken.None);

        // Assert
        result.IsError.Should().BeFalse();
        result.Value.Items.Should().HaveCount(3);
        result.Value.TotalCount.Should().Be(3);
        result.Value.TotalPages.Should().Be(1);

        // Cache deve ser populado após o miss
        await _cache.Received(1).SetAsync(
            Arg.Any<string>(),
            Arg.Any<GetEventsResponse>(),
            Arg.Any<TimeSpan?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldMapAvailableSeatsCorrectly()
    {
        // Arrange
        _cache.GetAsync<GetEventsResponse>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((GetEventsResponse?)null);

        var eventResult = Event.Create("Test", "desc", "SP",
            DateTime.UtcNow.AddDays(10),
            DateTime.UtcNow.AddDays(10).AddHours(2),
            EventCategory.Show);
        eventResult.Value.AddSeat("A1", "VIP", 200m);
        eventResult.Value.AddSeat("A2", "VIP", 200m);

        _repository.GetPagedAsync(1, 20, Arg.Any<CancellationToken>())
            .Returns(([eventResult.Value], 1));

        // Act
        var result = await _handler.Handle(new GetEventsQuery(1, 20), CancellationToken.None);

        // Assert
        result.Value.Items[0].AvailableSeats.Should().Be(2);
        result.Value.Items[0].MinPrice.Should().Be(200m);
    }

    // ── Helper ────────────────────────────────────────────────────────────────
    private static IReadOnlyList<Event> BuildSampleEvents(int count)
    {
        var events = new List<Event>();
        for (var i = 0; i < count; i++)
        {
            var r = Event.Create(
                $"Evento {i}", $"Descrição {i}", $"Local {i}",
                DateTime.UtcNow.AddDays(10 + i),
                DateTime.UtcNow.AddDays(10 + i).AddHours(2),
                EventCategory.Show);
            events.Add(r.Value);
        }
        return events;
    }
}

