using SecsMan.Plugins.Sdk;

namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class ReceiveMessagesStep
{
    private readonly CarrierWorkflowStep _carrierWorkflow = new();

    public async Task RunAsync(WorkflowContext workflow, IPluginPrimaryMessage primary, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        switch (primary.XMessage.Name.LocalName)
        {
            case "S5F1":
                await AlarmAsync(workflow, primary, ct);
                break;
            case "S6F11":
                var evt = await EventAsync(workflow, primary, ct);
                await _carrierWorkflow.RunAsync(workflow, evt, ct);
                break;
            default:
                workflow.RunningContext.Logger.LogWarning("({ToolId}) [Plugin] unsupported primary {MessageName}",
                    workflow.RunningContext.ToolId, primary.XMessage.Name);
                if (primary.ReplyExpected && !await primary.TryReplyAsync(null, ct))
                    throw new IOException($"Unable to reject {primary.XMessage.Name} (SystemBytes={primary.SystemBytes}).");
                break;
        }
    }

    private static async Task AlarmAsync(WorkflowContext workflow, IPluginPrimaryMessage primary, CancellationToken ct)
    {
        try
        {
            AlarmReportStep.Validate(primary.XMessage);
        }
        catch (InvalidDataException)
        {
            await ReplyAsync(primary, "S5F2", 1, ct);
            throw;
        }
        await ReplyAsync(primary, "S5F2", 0, ct);
        await new AlarmReportStep().RunAsync(workflow, primary.XMessage, ct);
    }

    private static async Task<CollectionEvent> EventAsync(WorkflowContext workflow, IPluginPrimaryMessage primary, CancellationToken ct)
    {
        CollectionEvent evt;
        try
        {
            evt = CollectionEvent.Decode(primary.XMessage, workflow.Definitions);
        }
        catch (InvalidDataException)
        {
            await ReplyAsync(primary, "S6F12", 1, ct);
            throw;
        }
        await ReplyAsync(primary, "S6F12", 0, ct);
        workflow.RunningContext.Logger.LogInformation("({ToolId}) [Plugin] event {EventName}", workflow.RunningContext.ToolId, evt.Name);
        return evt;
    }

    private static async Task ReplyAsync(IPluginPrimaryMessage primary, string name, byte ack, CancellationToken ct)
    {
        if (!primary.ReplyExpected) return;
        if (!await primary.TryReplyAsync(new XElement(name, B(ack)), ct))
            throw new IOException($"Unable to reply to {primary.XMessage.Name} (SystemBytes={primary.SystemBytes}).");
    }
}
