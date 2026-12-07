namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class ReleaseCarrierStep
{
    public async Task RunAsync(WorkflowContext workflow, CarrierRun carrier, CancellationToken ct)
        => Success(await workflow.SendAsync("S3F17", "S3F18",
            List(U4(1), A("CarrierRelease"), A(carrier.Id), U1(carrier.Port), List()), ct));
}
