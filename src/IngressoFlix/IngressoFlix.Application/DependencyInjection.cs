using ErrorOr;
using FluentValidation;
using IngressoFlix.Application.Abstractions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace IngressoFlix.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        // MediatR registra todos os Handlers, Behaviors do Assembly
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
        });

        // FluentValidation — registra todos os validators do Assembly
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        return services;
    }
}

// ── Pipeline Behavior: Validação ─────────────────────────────────────────────
/// <summary>
/// Intercepta todos os Commands/Queries e executa validação FluentValidation
/// antes de chegar no Handler. Garante fail-fast com erros tipados (ErrorOr).
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        if (!validators.Any()) return await next();

        var context = new ValidationContext<TRequest>(request);
        var failures = validators
            .Select(v => v.Validate(context))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count == 0) return await next();

        // Converte erros de FluentValidation para ErrorOr
        var errors = failures
            .Select(f => ErrorOr.Error.Validation(f.PropertyName, f.ErrorMessage))
            .ToList();

        // Tenta retornar ErrorOr<T> se o tipo de resposta suportar
        if (typeof(TResponse).IsGenericType &&
            typeof(TResponse).GetGenericTypeDefinition() == typeof(ErrorOr<>))
        {
            var method = typeof(ValidationErrorHelper)
                .GetMethod(nameof(ValidationErrorHelper.ToErrorOr))
                ?.MakeGenericMethod(typeof(TResponse).GetGenericArguments()[0]);

            if (method is not null)
                return (TResponse)method.Invoke(null, [errors])!;
        }

        throw new ValidationException(failures);
    }
}

// Helper para converter List<Error> → ErrorOr<T>
internal static class ValidationErrorHelper
{
    public static ErrorOr<T> ToErrorOr<T>(List<ErrorOr.Error> errors) => errors;
}

// ── Pipeline Behavior: Logging ────────────────────────────────────────────────
internal sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var requestName = typeof(TRequest).Name;
        logger.LogInformation("Iniciando {RequestName}", requestName);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var response = await next();
            sw.Stop();
            logger.LogInformation("Concluído {RequestName} em {ElapsedMs}ms", requestName, sw.ElapsedMilliseconds);
            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(ex, "Erro em {RequestName} após {ElapsedMs}ms", requestName, sw.ElapsedMilliseconds);
            throw;
        }
    }
}

