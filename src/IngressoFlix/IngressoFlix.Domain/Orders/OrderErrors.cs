using ErrorOr;

namespace IngressoFlix.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error BuyerEmailRequired =
        Error.Validation("Order.BuyerEmailRequired", "O e-mail do comprador é obrigatório.");

    public static readonly Error BuyerNameRequired =
        Error.Validation("Order.BuyerNameRequired", "O nome do comprador é obrigatório.");

    public static readonly Error OrderNotPending =
        Error.Conflict("Order.NotPending", "O pedido não está mais em estado pendente.");

    public static readonly Error NoTickets =
        Error.Validation("Order.NoTickets", "O pedido deve conter ao menos um ingresso.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Order.AlreadyCancelled", "O pedido já foi cancelado.");

    public static readonly Error NotFound =
        Error.NotFound("Order.NotFound", "Pedido não encontrado.");

    public static readonly Error DuplicateRequest =
        Error.Conflict("Order.DuplicateRequest", "Requisição duplicada detectada.");
}

