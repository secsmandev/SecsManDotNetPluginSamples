namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class CreateControlJobStep
{
    public async Task<string> RunAsync(WorkflowContext workflow, string pJobId, CancellationToken ct)
    {
        var id = workflow.CJobId;
        var request = List(A(""), A("ControlJob"), List(
            Attribute("ObjID", A(id)), Attribute("ProcessOrderManagement", U1(1)),
            Attribute("StartMethod", Bool(true)),
            Attribute("ProcessingCtrlSpec", List(List(A(pJobId), List(), List())))));
        var reply = Items(await workflow.SendAsync("S14F9", "S14F10", request, ct), 3);
        Success(reply[2]);
        if (Text(reply[0]) != id) throw new InvalidDataException("S14F10 returned an unexpected control job ID.");
        var attributes = Items(reply[1]).Select(item => Items(item, 2))
            .ToDictionary(parts => Text(parts[0]), parts => parts[1], StringComparer.Ordinal);
        if (attributes.TryGetValue("ObjID", out var echoedId) && Text(echoedId) != id)
            throw new InvalidDataException("S14F10 echoed an unexpected ObjID.");
        if (attributes.TryGetValue("ProcessingCtrlSpec", out var spec))
        {
            var entry = Items(Items(spec, 1)[0], 3);
            if (Text(entry[0]) != pJobId)
                throw new InvalidDataException("S14F10 returned an unexpected process job association.");
            Items(entry[1]);
            Items(entry[2]);
        }
        return id;
    }
}
