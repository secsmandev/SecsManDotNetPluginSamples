using SecsMan.Plugins.Sdk;

namespace SecsMan.Plugins.Sample.EAP01;

public class SamplePlugin : ISecsManPlugin
{
    private PluginContext? _pluginContext;

    public async ValueTask OnLoadedAsync(PluginContext pluginCtx, CancellationToken ct)
    {
        _pluginContext = pluginCtx;
        var version = ((ISecsManPlugin)this).Version;
        var message = $"{GetType().Name} loaded";
        pluginCtx.Logger.LogInformation("({ToolId}) [Plugin] {Version} {Message}", pluginCtx.ToolId, version, message);
        await pluginCtx.Publisher.Publish(
            new PluginLogEvent(pluginCtx.ToolId, version, LogLevel.Information, message, DateTimeOffset.UtcNow),
            ct);
    }

    public async ValueTask OnUnloadingAsync(CancellationToken ct)
    {
        var pluginCtx = _pluginContext
            ?? throw new InvalidOperationException("Plugin context is unavailable before OnLoadedAsync.");
        var version = ((ISecsManPlugin)this).Version;
        var message = $"{GetType().Name} unloaded";
        pluginCtx.Logger.LogInformation("({ToolId}) [Plugin] {Version} {Message}", pluginCtx.ToolId, version, message);
        await pluginCtx.Publisher.Publish(
            new PluginLogEvent(pluginCtx.ToolId, version, LogLevel.Information, message, DateTimeOffset.UtcNow),
            ct);
    }

    public async Task RunAsync(PluginRunningContext runningCtx, CancellationToken ct)
    {
        var definitions = await runningCtx.DefinitionCache.GetDefinitionSetAsync(runningCtx.ToolId, ct)
            ?? throw new InvalidOperationException("Import the EAP01 equipment definitions before running this plugin.");
        var workflow = new WorkflowContext(runningCtx, definitions);
        var messages = new ReceiveMessagesStep();
        
        await new InitializeEquipmentStep().RunAsync(workflow, ct);
        
        await foreach (var primary in runningCtx.Secs.ReceivePrimaryMessagesAsync(ct))
            await messages.RunAsync(workflow, primary, ct);
    }
}
