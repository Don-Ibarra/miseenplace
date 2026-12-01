using Microsoft.Extensions.Logging;

namespace MiseEnPlace.Application.Sessions;

/// <summary>
/// Se notifica después de guardar: el estado ya es consistente y los clientes se resincronizan con
/// <c>JoinSession</c>, así que un fallo del canal en tiempo real no debe convertir el request en un error.
/// </summary>
internal static partial class SafeNotification
{
    public static async Task SendAsync(ILogger logger, string eventName, Guid sessionId, Func<Task> notify)
    {
        try
        {
            await notify();
        }
#pragma warning disable CA1031 // Cualquier fallo del notificador se descarta a propósito (SPEC §5.1).
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogNotificationFailed(logger, eventName, sessionId, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo notificar {EventName} de la sesión {SessionId}")]
    private static partial void LogNotificationFailed(ILogger logger, string eventName, Guid sessionId, Exception ex);
}
