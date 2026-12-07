using SecsMan.Plugins.Sdk;

namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class WorkflowContext
{
    public PluginRunningContext RunningContext { get; }
    public PluginDefinitionSet Definitions { get; }
    public string Recipe => "PP01";
    public byte Capacity => 25;
    public string PJobId => "PJob01";
    public string CJobId => "CJob01";

    public WorkflowContext(PluginRunningContext runningCtx, PluginDefinitionSet definitions)
    {
        RunningContext = runningCtx;
        Definitions = definitions;
        if (definitions.ReportIds.Count == 0 || definitions.Ceids.Count == 0 || definitions.Ceids.All(ceid => ceid.Disabled))
            throw new InvalidOperationException("EAP01 report and event definitions are required.");
    }

    public async Task<XElement> SendAsync(string name, string replyName, XElement? body, CancellationToken ct)
    {
        RunningContext.Logger.LogInformation("({ToolId}) [Plugin] {Message}", RunningContext.ToolId, name);
        var request = new XElement(name, new XAttribute("W", true), body);
        var reply = await RunningContext.Secs.SendAsync(request, ct);
        if (reply is null || reply.Name != replyName)
            throw new InvalidDataException($"{name} expected {replyName}, received {reply?.Name.ToString() ?? "no reply"}.");
        return Body(reply);
    }

    public async Task RequireRemoteAsync(bool requireJobSpace, CancellationToken ct)
    {
        var ids = requireJobSpace ? List(U4(Svids.ControlState), U4(Svids.CJobSpace)) : List(U4(Svids.ControlState));
        var reply = await SendAsync("S1F3", "S1F4", ids, ct);
        var values = Items(reply, requireJobSpace ? 2 : 1);
        var control = Number(values[0]);
        await RunningContext.Publisher.Publish(new EqpControlChangedEvent(RunningContext.ToolId, control switch
        {
            4 => EqpControlEnum.Local,
            5 => EqpControlEnum.Remote,
            _ => EqpControlEnum.Unknown
        }), ct);
        if (control != 5) throw new InvalidOperationException($"Equipment is not Remote (ControlState={control}).");
        if (requireJobSpace && Number(values[1]) == 0)
            throw new InvalidOperationException("No control job space is available.");
    }
}
