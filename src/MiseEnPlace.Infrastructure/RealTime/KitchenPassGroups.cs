using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Infrastructure.RealTime;

public static class KitchenPassGroups
{
    public static string Session(Guid sessionId) => $"kitchen-session:{sessionId:N}";

    public static string Station(Guid sessionId, KitchenStation station) =>
        $"kitchen-session:{sessionId:N}:station:{station}";

    /// <summary>
    /// Grupo de la estación del paso más el del pase, que supervisa todo. Sin repetidos: si el paso es del pase,
    /// la conexión recibiría el evento dos veces.
    /// </summary>
    public static IReadOnlyList<string> StationAndPass(Guid sessionId, KitchenStation station) =>
        station == KitchenStation.Pass
            ? [Station(sessionId, KitchenStation.Pass)]
            : [Station(sessionId, station), Station(sessionId, KitchenStation.Pass)];
}
