using SecsMan.Plugins.Sdk;

namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class CarrierWorkflowStep
{
    private CarrierRun? _carrier;
    private string? _pJobId;
    private string? _cJobId;

    public async Task RunAsync(WorkflowContext workflow, CollectionEvent evt, CancellationToken ct)
    {
        switch (evt.Id)
        {
            case Ceids.LoadPortAccessModeChanged:
                await new CheckJobPrerequisitesStep().RunAsync(workflow, ct);
                break;
            case Ceids.CIDRead:
                if (Number(evt.Field("LoadPortId")) != 1)
                    throw new InvalidDataException("The EAP01 sample requires load port 1.");
                if (_carrier is not null)
                    throw new InvalidOperationException($"Carrier {_carrier.Id} is still on port {_carrier.Port}.");
                _carrier = new CarrierRun(1, Text(evt.Field("CarrierId")));
                await new CheckJobPrerequisitesStep().RunAsync(workflow, ct);
                await new ProceedWithCarrierStep().RunAsync(workflow, _carrier, null, ct);
                break;
            case Ceids.SlotMapAvailable:
                await ProceedWithSlotMapAsync(workflow, evt, RequireCarrier(evt), ct);
                break;
            case Ceids.SlotMapVerificationOk:
                var carrier = RequireCarrier(evt);
                ValidateCarrier(evt, carrier);
                _pJobId = await new CreateProcessJobStep().RunAsync(workflow, carrier, ct);
                _cJobId = await new CreateControlJobStep().RunAsync(workflow, _pJobId, ct);
                break;
            case Ceids.CJobQueued or Ceids.CJobQueuedToSelected or Ceids.CJobSelectedToExecuting:
                ValidateJob(evt, "CJobId", _cJobId);
                break;
            case Ceids.PJobSettingUpToProcessing or Ceids.PJobStartedToProcessing or Ceids.PJobProcessingToCompleted:
                ValidateJob(evt, "PJobId", _pJobId);
                break;
            case Ceids.CJobExecutingToCompleted:
                ValidateJob(evt, "CJobId", _cJobId);
                await new ReleaseCarrierStep().RunAsync(workflow, RequireCarrier(evt), ct);
                break;
            case Ceids.CarrierComplete or Ceids.ReadyToUnload:
                ValidateCarrier(evt, RequireCarrier(evt));
                break;
            case Ceids.CarrierRemoved:
                if (Number(evt.Field("LoadPortId")) != RequireCarrier(evt).Port)
                    throw new InvalidDataException("CarrierRemoved returned an unexpected load port.");
                _carrier = null;
                _pJobId = null;
                _cJobId = null;
                await workflow.RunningContext.Publisher.Publish(new PluginReplacementRequestedEvent(
                    workflow.RunningContext.ToolId, Version, "CarrierRemoved", DateTimeOffset.UtcNow), ct);
                break;
        }
    }

    // The carrier cycle is complete here, so it is a safe point for SECSMan to swap in an uploaded candidate.
    private static string Version => typeof(CarrierWorkflowStep).Assembly.GetName().Version?.ToString(4) ?? "0.0.0.0";

    private CarrierRun RequireCarrier(CollectionEvent evt) => _carrier
        ?? throw new InvalidOperationException($"{evt.Name} received before a carrier was identified.");

    private static async Task ProceedWithSlotMapAsync(
        WorkflowContext workflow, CollectionEvent evt, CarrierRun carrier, CancellationToken ct)
    {
        ValidateCarrier(evt, carrier);
        Ack(evt.Field("SlotMapStatus"), 1);
        var map = evt.Field("SlotMap");
        var entries = Items(map);
        if (entries.Length == 0 || entries.Length > workflow.Capacity)
            throw new InvalidDataException("SlotMap is empty or exceeds carrier capacity.");
        var substrates = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var fields = Items(entry, 2);
            Text(fields[0], true);
            if (!substrates.Add(Text(fields[1])))
                throw new InvalidDataException("Duplicate substrate in SlotMap.");
        }
        await new ProceedWithCarrierStep().RunAsync(workflow, carrier, map, ct);
    }

    private static void ValidateCarrier(CollectionEvent evt, CarrierRun carrier)
    {
        if (Number(evt.Field("LoadPortId")) != carrier.Port || Text(evt.Field("CarrierId")) != carrier.Id)
            throw new InvalidDataException($"{evt.Name} does not match carrier {carrier.Id} on port {carrier.Port}.");
    }

    private static void ValidateJob(CollectionEvent evt, string field, string? id)
    {
        if (id is null)
            throw new InvalidOperationException($"{evt.Name} received before {field} was created.");
        if (Text(evt.Field(field)) != id)
            throw new InvalidDataException($"{evt.Name} returned an unexpected {field}.");
    }
}

internal sealed record CarrierRun(byte Port, string Id);
