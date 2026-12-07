namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class CheckJobPrerequisitesStep
{
    public async Task RunAsync(WorkflowContext workflow, CancellationToken ct)
    {
        var recipes = Items(await workflow.SendAsync("S7F19", "S7F20", null, ct));
        if (!recipes.Select(item => Text(item)).Contains(workflow.Recipe, StringComparer.Ordinal))
            throw new InvalidOperationException($"Recipe {workflow.Recipe} is not available on the equipment.");
        if (Number(await workflow.SendAsync("S16F21", "S16F22", null, ct)) == 0)
            throw new InvalidOperationException("No process job space is available.");
        await workflow.RequireRemoteAsync(true, ct);
    }
}
