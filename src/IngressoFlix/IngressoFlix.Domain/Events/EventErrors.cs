using ErrorOr;

namespace IngressoFlix.Domain.Events;

public static class EventErrors
{
    public static readonly Error TitleRequired =
        Error.Validation("Event.TitleRequired", "O título do evento é obrigatório.");

    public static readonly Error LocationRequired =
        Error.Validation("Event.LocationRequired", "O local do evento é obrigatório.");

    public static readonly Error StartDateMustBeFuture =
        Error.Validation("Event.StartDateMustBeFuture", "A data de início deve ser no futuro.");

    public static readonly Error EndDateMustBeAfterStart =
        Error.Validation("Event.EndDateMustBeAfterStart", "A data de término deve ser após a data de início.");

    public static readonly Error SeatAlreadyExists =
        Error.Conflict("Event.SeatAlreadyExists", "Já existe um assento com esse número nesta seção.");

    public static readonly Error NotFound =
        Error.NotFound("Event.NotFound", "Evento não encontrado.");
}

public static class SeatErrors
{
    public static readonly Error NotAvailable =
        Error.Conflict("Seat.NotAvailable", "O assento não está disponível para reserva.");

    public static readonly Error NotReserved =
        Error.Conflict("Seat.NotReserved", "O assento não está em estado de reserva.");

    public static readonly Error NotFound =
        Error.NotFound("Seat.NotFound", "Assento não encontrado.");
}

