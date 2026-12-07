namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class CreateProcessJobStep
{
    public async Task<string> RunAsync(WorkflowContext workflow, CarrierRun carrier, CancellationToken ct)
    {
        var id = workflow.PJobId;
        var request = List(U4(1), List(List(A(id), B(0x0D),
            List(List(A(carrier.Id), List(U1(0)))),
            List(U1(1), A(workflow.Recipe), List()), Bool(true), List())));
        var reply = Items(await workflow.SendAsync("S16F15", "S16F16", request, ct), 2);
        var ids = Items(reply[0], 1);
        var ack = Items(reply[1], 2);
        if (ack[0].Name != "Boolean" || ack[0].HasElements ||
            !bool.TryParse(ack[0].Value, out var accepted) || !accepted)
            throw new InvalidOperationException($"Process job {id} was rejected: {reply[1]}");
        Items(ack[1], 0);
        if (Text(ids[0]) != id) throw new InvalidDataException("S16F16 returned an unexpected process job ID.");
        return id;
    }
}
