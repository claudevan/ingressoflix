using ErrorOr;
using IngressoFlix.Domain.Common;

namespace IngressoFlix.Domain.Events;

/// <summary>
/// Aggregate root representando um Evento (show, peça, etc.).
/// Contém os Assentos disponíveis para compra.
/// </summary>
public sealed class Event : AggregateRoot
{
    private readonly List<Seat> _seats = [];

    public string Title { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public string Location { get; private set; } = default!;
    public DateTime StartsAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public EventCategory Category { get; private set; }
    public string? ImageUrl { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public IReadOnlyList<Seat> Seats => _seats.AsReadOnly();

    // Construtor para EF Core
    private Event() { }

    private Event(
        Guid id,
        string title,
        string description,
        string location,
        DateTime startsAt,
        DateTime endsAt,
        EventCategory category,
        string? imageUrl) : base(id)
    {
        Title = title;
        Description = description;
        Location = location;
        StartsAt = startsAt;
        EndsAt = endsAt;
        Category = category;
        ImageUrl = imageUrl;
        IsActive = true;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Factory method — única forma de criar um Evento válido.
    /// Garante as invariantes de domínio antes de instanciar.
    /// </summary>
    public static ErrorOr<Event> Create(
        string title,
        string description,
        string location,
        DateTime startsAt,
        DateTime endsAt,
        EventCategory category,
        string? imageUrl = null)
    {
        var errors = new List<Error>();

        if (string.IsNullOrWhiteSpace(title))
            errors.Add(EventErrors.TitleRequired);

        if (string.IsNullOrWhiteSpace(location))
            errors.Add(EventErrors.LocationRequired);

        if (startsAt <= DateTime.UtcNow)
            errors.Add(EventErrors.StartDateMustBeFuture);

        if (endsAt <= startsAt)
            errors.Add(EventErrors.EndDateMustBeAfterStart);

        if (errors.Count > 0)
            return errors;

        return new Event(Guid.NewGuid(), title, description, location, startsAt, endsAt, category, imageUrl);
    }

    /// <summary>
    /// Adiciona um assento ao evento. Invariante: número de assento deve ser único por evento.
    /// </summary>
    public ErrorOr<Seat> AddSeat(string seatNumber, string section, decimal price)
    {
        if (_seats.Any(s => s.SeatNumber == seatNumber && s.Section == section))
            return EventErrors.SeatAlreadyExists;

        var seat = Seat.Create(Id, seatNumber, section, price);
        _seats.Add(seat);
        return seat;
    }

    public void Deactivate() => IsActive = false;
}

