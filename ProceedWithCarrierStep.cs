namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class ProceedWithCarrierStep
{
    public async Task RunAsync(WorkflowContext workflow, CarrierRun carrier, XElement? slotMap, CancellationToken ct)
    {
        var attributes = List(Attribute("Capacity", U1(workflow.Capacity)));
        if (slotMap is not null)
        {
            attributes.Add(Attribute("SlotMap", List(Items(slotMap).Select(_ => U1(3)).ToArray())));
            attributes.Add(Attribute("ContentMap", new XElement(slotMap)));
        }
        Success(await workflow.SendAsync("S3F17", "S3F18",
            List(U4(1), A("ProceedWithCarrier"), A(carrier.Id), U1(carrier.Port), attributes), ct));
    }
}
