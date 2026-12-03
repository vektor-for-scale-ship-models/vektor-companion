using System.Collections.ObjectModel;

namespace Vektor.DroneCan;

public interface IDroneCanDefinitionProvider
{
    ValueTask<DroneCanDataTypeRegistry> GetDefinitionsAsync(
        bool refresh,
        CancellationToken cancellationToken);
}

public interface IDroneCanTransportService
{
    ValueTask StartAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    ValueTask StopAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    IAsyncEnumerable<DroneCanTransfer> Transfers(CancellationToken cancellationToken);
    ValueTask SendAsync(DroneCanTransfer transfer, CancellationToken cancellationToken);
}

public interface IDroneCanNodeDiscoveryService
{
    ReadOnlyObservableCollection<DroneCanNode> Nodes { get; }
    ValueTask StartAsync(CancellationToken cancellationToken);
    ValueTask StopAsync(CancellationToken cancellationToken);
}

public interface IDroneCanParameterService
{
    ValueTask<IReadOnlyList<DroneCanParameter>> GetAllAsync(
        byte nodeId,
        CancellationToken cancellationToken);

    ValueTask<DroneCanParameter> SetAsync(
        byte nodeId,
        DroneCanParameter parameter,
        CancellationToken cancellationToken);
}
