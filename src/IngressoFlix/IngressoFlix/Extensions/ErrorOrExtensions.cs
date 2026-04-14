using ErrorOr;

namespace IngressoFlix.Extensions;

/// <summary>
/// Converte resultados ErrorOr em IResult do ASP.NET Core Minimal API.
/// Mapeamento de tipos de erro → HTTP status codes:
///   Validation → 400 Bad Request
///   NotFound   → 404 Not Found
///   Conflict   → 409 Conflict
///   Unexpected → 500 Internal Server Error
/// </summary>
public static class ErrorOrExtensions
{
    public static IResult ToApiResult<T>(this ErrorOr<T> result)
        => result.Match(
            value => Results.Ok(value),
            errors => errors.ToProblemResult());

    public static IResult ToCreatedResult<T>(this ErrorOr<T> result, string location)
        => result.Match(
            value => Results.Created(location, value),
            errors => errors.ToProblemResult());

    private static IResult ToProblemResult(this IReadOnlyList<Error> errors)
    {
        if (errors.Count == 0)
            return Results.Problem(statusCode: 500);

        var firstError = errors[0];

        var statusCode = firstError.Type switch
        {
            ErrorType.Validation => 400,
            ErrorType.NotFound   => 404,
            ErrorType.Conflict   => 409,
            _                    => 500
        };

        if (errors.All(e => e.Type == ErrorType.Validation))
        {
            var validationErrors = errors.ToDictionary(
                e => e.Code,
                e => new[] { e.Description });

            return Results.ValidationProblem(
                validationErrors,
                statusCode: 400,
                title: "Erro de validação");
        }

        return Results.Problem(
            title: firstError.Code,
            detail: firstError.Description,
            statusCode: statusCode);
    }
}

