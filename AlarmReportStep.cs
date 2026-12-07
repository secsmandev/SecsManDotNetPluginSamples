namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class AlarmReportStep
{
    public static void Validate(XElement message)
    {
        var fields = Items(Body(message), 3);
        if (fields[0].Name != "Binary" || Number(fields[0]) > byte.MaxValue)
            throw new InvalidDataException("ALCD must be one byte.");
        Number(fields[1]);
        Text(fields[2], true);
    }

    public Task RunAsync(WorkflowContext workflow, XElement message, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var fields = Items(Body(message), 3);
        var code = Number(fields[0]);
        var id = Number(fields[1]);
        workflow.RunningContext.Logger.LogInformation("({ToolId}) [Plugin] alarm {AlarmId}: {AlarmText}, set={Set}",
            workflow.RunningContext.ToolId, id, fields[2].Value, (code & 0x80) != 0);
        return Task.CompletedTask;
    }
}
