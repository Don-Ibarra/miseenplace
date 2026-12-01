using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace MiseEnPlace.Application.Common.Behaviors;

/// <summary>Registra nombre y duración de cada request. Nunca el payload: puede tener datos del chef.</summary>
public sealed partial class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public const int SlowRequestThresholdMs = 500;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var startedAt = Stopwatch.GetTimestamp();
        try
        {
            return await next(cancellationToken);
        }
        finally
        {
            var elapsedMs = (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            var requestName = typeof(TRequest).Name;
            if (elapsedMs > SlowRequestThresholdMs)
            {
                LogSlowRequest(logger, requestName, elapsedMs);
            }
            else
            {
                LogRequest(logger, requestName, elapsedMs);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{RequestName} procesado en {ElapsedMs} ms")]
    private static partial void LogRequest(ILogger logger, string requestName, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} lento: {ElapsedMs} ms")]
    private static partial void LogSlowRequest(ILogger logger, string requestName, long elapsedMs);
}
