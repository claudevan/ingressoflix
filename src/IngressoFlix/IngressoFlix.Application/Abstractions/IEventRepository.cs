using IngressoFlix.Domain.Events;

namespace IngressoFlix.Application.Abstractions;

public interface IEventRepository
{
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retorna lista paginada de eventos ativos.
    /// </summary>
    Task<(IReadOnlyList<Event> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Busca eventos usando pg_trgm para fuzzy search (tolerância a erros de digitação).
    /// Ex: "cazinha" retorna "casinha".
    /// </summary>
    Task<IReadOnlyList<Event>> SearchAsync(string term, int limit = 20, CancellationToken ct = default);

    Task<Event> AddAsync(Event @event, CancellationToken ct = default);
    Task UpdateAsync(Event @event, CancellationToken ct = default);
}

