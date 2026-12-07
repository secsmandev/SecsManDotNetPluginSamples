# SECSMan 插件开发指南

中文 | [English](#secsman-plugin-development-guide)

本指南介绍如何用 C# 开发、部署和更新 SECSMan .NET 插件。[EAP01 示例](./SamplePlugin.cs)展示了一个使用插件 SDK 与设备通信的 Carrier 工作流。

> 插件与 SECSMan 在同一进程中运行，并非安全沙箱。仅加载可信代码，并先使用模拟设备验证。示例流程和报文不代表所有设备均适用，也不保证符合所有 GEM/GEM300 标准。

## 1. 准备

- 安装与目标 SECSMan 兼容的 .NET 10 SDK；仓库的 [global.json](../global.json) 指定了 SDK 版本。
- 准备已运行的 SECSMan、有效许可证和配置了通信参数的 Tool。
- 获取与部署的 SECSMan 版本匹配的 `SecsMan.Plugins.Sdk.dll`。本示例在 [lib](./lib) 中提供一份；升级宿主时，应同步更新 SDK 并重新构建、测试插件。
- 若插件使用设备定义，在 Tool 的 Configuration 中导入对应的 JSON 定义。EAP01 使用 [SampleEAP01.json](../SecsMan.Infrastructure/Persistence/SampleData/Sample01/SampleEAP01.json)；导入可能覆盖现有定义，请先备份。

SECSMan 管理 Tool 的 HSMS 连接；插件通过 SDK 会话收发消息，不需要自己创建连接。

## 2. 创建项目

```shell
dotnet new classlib -n MySecsManPlugin -f net10.0
cd MySecsManPlugin
```

将匹配的 SDK DLL 复制到 `lib`，使用如下项目文件。包版本与本示例一致；如升级 SDK，请检查目标宿主使用的版本。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <Version>1.0.0.0</Version>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="MediatR" Version="12.5.0" />
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" Version="10.0.0" />
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.0" />
    <Reference Include="SecsMan.Plugins.Sdk">
      <HintPath>lib\SecsMan.Plugins.Sdk.dll</HintPath>
    </Reference>
  </ItemGroup>
</Project>
```

要求与限制：

- DLL 中必须恰好有一个非抽象的 `ISecsManPlugin` 实现，且可通过无参构造函数实例化。
- 上传校验要求程序集版本包含四个数字，例如 `1.0.0.0`；建议为每个热替换候选使用不同版本。同名同版本的当前插件不能作为候选。
- 上传接口只接收一个插件 DLL 和可选的同名 PDB，**不会上传整个构建输出或第三方依赖**。SDK 契约及宿主提供的依赖由宿主解析；其他依赖必须在部署环境中可解析，不能仅因为它们存在于本地 `bin` 目录就假设上传后可用。优先保持插件依赖简单，并在目标环境验证。
- Windows 和 Linux 可以使用同一个跨平台程序集，但插件及其依赖必须支持目标平台。

## 3. 实现插件

将生成的 `Class1.cs` 替换为以下最小实现。它记录收到的 primary message，并尝试拒绝需要回复但尚未实现处理的消息；它不是完整的设备协议实现。

```csharp
using Microsoft.Extensions.Logging;
using SecsMan.Plugins.Sdk;

namespace MySecsManPlugin;

public sealed class Plugin : ISecsManPlugin
{
    public ValueTask OnLoadedAsync(PluginContext context, CancellationToken ct)
    {
        context.Logger.LogInformation("Plugin loaded for {ToolId}", context.ToolId);
        return ValueTask.CompletedTask;
    }

    public async Task RunAsync(PluginRunningContext context, CancellationToken ct)
    {
        await foreach (var primary in context.Secs.ReceivePrimaryMessagesAsync(ct))
        {
            context.Logger.LogInformation(
                "Received {Message} ({SystemBytes})",
                primary.XMessage.Name, primary.SystemBytes);

            if (primary.ReplyExpected && !await primary.TryReplyAsync(null, ct))
                throw new IOException($"Could not reject {primary.XMessage.Name}.");
        }
    }

    public ValueTask OnUnloadingAsync(CancellationToken ct)
    {
        return ValueTask.CompletedTask;
    }
}
```

`TryReplyAsync(null, ct)` 表示拒绝未知消息，宿主会发送 S9F7；实际插件应按设备协议识别和校验消息并发送正确回复。对于 Active Tool 收到的带 W 位 S6F11，宿主会在消息交给插件前自动发送成功的 S6F12，因此插件不能再改变该回复。

### 生命周期和上下文

| 接口 | 用途 |
| --- | --- |
| `OnLoadedAsync(PluginContext, ct)` | 加载后调用；上下文提供 Tool ID、插件 ID、文件路径、日志和事件发布器。 |
| `RunAsync(PluginRunningContext, ct)` | Runner 的业务入口；上下文提供 SECS 会话、日志、事件发布器、定义缓存和宿主配置。 |
| `OnUnloadingAsync(ct)` | 卸载前调用；停止插件自己的后台工作并释放资源。 |
| `DisposeAsync()` | 异步释放资源；接口有默认空实现，按需实现。 |

`Name` 和 `Version` 默认分别来自类型名和程序集版本，也可以实现接口属性来自定义显示；上传校验仍使用程序集版本。始终将 `ct` 传给异步操作，停止时结束循环并清理后台任务。`RunAsync` 返回或抛出异常并不等于 Runner 已停止：宿主记录结果并等待下一条 primary message 后开始新一轮。不要假定每轮只执行一次；需要持续接收时使用上述循环。

## 4. 收发 SECS 消息

SDK 使用 `XElement` 表示 SECS XML，元素名为 `S{stream}F{function}`，数据项使用 `List`、`Binary`、`ASCII`、`U4` 等格式名称。例如发送 S1F1 并检查回复：

```csharp
using System.Xml.Linq;

var request = new XElement("S1F1", new XAttribute("W", true));
var reply = await context.Secs.SendAsync(request, ct);
if (reply?.Name.LocalName != "S1F2")
    throw new InvalidDataException("Expected S1F2.");
```

`SendAsync` 用于发送 primary；W 为 `true` 时等待回复，否则返回 `null`。回复设备的 primary 应使用该消息的 `TryReplyAsync`，不能用 `SendAsync`。每个会话同一时刻只允许一个 `ReceivePrimaryMessagesAsync` 接收器。

例如，设备协议要求成功确认 S6F11 时，可在校验消息后发送 S6F12：

```csharp
if (primary.XMessage.Name.LocalName == "S6F11" && primary.ReplyExpected)
{
    var reply = new XElement("S6F12", new XElement("Binary", "00"));
    if (!await primary.TryReplyAsync(reply, ct))
        throw new IOException("Unable to reply to S6F11.");
}
```

`Binary` 内容是十六进制字节；回复必须使用相同 Stream、下一个 Function 且 W 为 `false`。请遵循设备协议验证报文、选择 ACK 并及时回复；不要用 S6F12 回复其他类型的消息。如果宿主已经自动回复，`TryReplyAsync` 可能返回 `true`，但不会发送新的回复。更多消息构造和错误处理示例见 [SecsXml.cs](./SecsXml.cs) 和 [ReceiveMessagesStep.cs](./ReceiveMessagesStep.cs)。

## 5. 使用定义、配置和事件

通过 `DefinitionCache` 获取当前 Tool 的定义：

```csharp
var definitions = await context.DefinitionCache.GetDefinitionSetAsync(context.ToolId, ct)
    ?? throw new InvalidOperationException("Tool definitions are unavailable.");

var ceid = definitions.Ceids.FirstOrDefault(x => x.Value == 105);
var report = definitions.ReportIds.FirstOrDefault(x => x.Value == 202);
var svid = definitions.Svids.FirstOrDefault(x => x.Value == 302);
var ecid = definitions.Ecids.FirstOrDefault(x => x.Id == 3001);
var setting = definitions.CustomConfigs.FirstOrDefault(x => x.Name == "Line")?.Value;
```

找不到 Tool 时返回 `null`，定义关系无效时抛出 `InvalidOperationException`；返回非空不代表包含业务所需的定义，应自行检查。ECID/DVID 的 `Id` 是标识符，`Value` 是配置值文本。`context.Configuration` 是宿主配置；不要假定 EAP01 示例读取了插件专用配置。

使用 `Publisher` 发布 SDK 事件。例如：

```csharp
using Microsoft.Extensions.Logging;
using SecsMan.Plugins.Sdk;

await context.Publisher.Publish(
    new EqpControlChangedEvent(context.ToolId, EqpControlEnum.Remote), ct);
await context.Publisher.Publish(
    new PluginLogEvent(context.ToolId, ((ISecsManPlugin)this).Version,
        LogLevel.Information, "Equipment is remote.", DateTimeOffset.UtcNow), ct);
```

示例片段位于 `ISecsManPlugin` 实例方法中。只有在设备状态已确认时才发布相应状态事件。Dashboard 事件契约见 [SDK 目录](../SecsMan.Plugin.Sdk)，包括设备、LoadPort、Carrier、Control Job、Process Job 和晶圆状态；`PluginLogEvent` 用于插件日志。

## 6. 构建、上传和运行

在自己的项目目录运行：

```shell
dotnet build -c Debug
```

输出位于 `bin\Debug\net10.0`。在 SECSMan 中：

1. 打开目标 Tool，进入 **Runners → .NET Plugin**。
2. 上传插件 DLL；调试时可同时上传同名 PDB（DLL 与 PDB 总大小不超过 100 MB）。
3. 选择插件并点击 **Load**；也可直接运行，宿主会自动加载已选插件。
4. 完成 Active 的 Connect 或 Passive 的 Listen/连接，点击 **Run**。
5. 在 Log View、服务端日志和 Dashboard 中检查结果。要卸载、切换或删除当前插件，请先 **Stop**。

调试时可使用 Debug 构建和匹配的 PDB，将调试器附加到 SECSMan 进程。插件内异常会记录到日志；请在测试设备上验证取消、断线、重复报文、超时和资源释放。

## 7. 热替换

1. 为新程序集设置不同的四段版本号，构建并测试。
2. 在已有选中插件的 Tool 的 **热替换 / Hot Replacement** 区域上传新 DLL（及可选 PDB）作为候选。
3. 当前插件在业务安全点发布事件：

   ```csharp
   await context.Publisher.Publish(
       new PluginReplacementRequestedEvent(
           context.ToolId, ((ISecsManPlugin)this).Version,
           "CarrierRemoved", DateTimeOffset.UtcNow), ct);
   ```

4. 有候选且请求被接受时，宿主结束当前 primary 消息流；处理完当前消息后让 `RunAsync` 尽快返回。约 10 秒宽限后宿主会取消该轮。未处理的排队消息保留给新插件。
5. 宿主卸载旧插件、加载并运行候选；加载失败时尝试恢复旧插件。查看页面上的替换状态和日志。没有候选时请求会被忽略，当前插件继续运行。

替换不重启 SECSMan，也不会为了替换主动重建 HSMS 连接。插件应自行设计安全点和状态恢复，并测试替换和回滚；替换期间不要假定内存状态会自动迁移。

## 8. EAP01 示例与验证

- [SamplePlugin.cs](./SamplePlugin.cs)：加载、初始化和持续接收。
- [InitializeEquipmentStep.cs](./InitializeEquipmentStep.cs)：通信、报告和事件初始化。
- [ReceiveMessagesStep.cs](./ReceiveMessagesStep.cs) 和 [CollectionEvent.cs](./CollectionEvent.cs)：处理 S5F1/S6F11、解析事件。
- [CarrierWorkflowStep.cs](./CarrierWorkflowStep.cs) 和其他 `*Step.cs`：Carrier、Process Job、Control Job 业务流程；CarrierRemoved 时请求热替换。
- [WorkflowContext.cs](./WorkflowContext.cs) 和 [Constants.cs](./Constants.cs)：示例状态、固定业务参数及 ID。示例使用 LoadPort 1、容量 25 和 Recipe `PP01`，需要针对实际设备调整。

初始化会清除并重新定义设备报告，禁用后重新启用事件；运行前请确认设备允许这些操作。

在本目录构建示例：

```shell
dotnet build
dotnet build -p:SecsManSdkPath="C:\path\to\SecsMan.Plugins.Sdk.dll"
```

第二条命令可选，用于指定匹配的 SDK。默认 DLL 位于 `bin\Debug\net10.0\SecsMan.Plugins.Sample.EAP01.dll`。

从仓库根目录运行以下命令，验证示例与配套 SML 场景及部分错误路径；这不替代与实际设备的集成测试：

```shell
cd scripts
dotnet run verify-sample-plugin.cs --no-cache
```

### 常见问题

- **无法上传或加载**：检查四段程序集版本、唯一的可实例化插件类型、SDK/宿主版本和依赖，并查看服务端日志。
- **没有业务响应**：检查 Tool 连接、Runner 是否运行、设备消息格式和定义是否匹配；`RunAsync` 结束后需有新的 primary 才会启动下一轮。
- **设备回复超时**：确认 W 位、处理时序和回复的 Stream/Function；检查 SECS 日志和自动 S6F12 行为。
- **Dashboard 未更新**：确认插件在状态变化后发布了正确的 SDK 事件，且 Tool 配置与报文内容匹配。

---

# SECSMan Plugin Development Guide

[中文](#secsman-插件开发指南) | English

This guide covers developing, deploying, and updating SECSMan .NET plugins in C#. The [EAP01 sample](./SamplePlugin.cs) demonstrates a Carrier workflow using the plugin SDK.

> Plugins run inside the SECSMan process, not in a security sandbox. Load trusted code only and validate it against simulated equipment first. The sample workflow and messages are not suitable for every device and do not guarantee compliance with all GEM/GEM300 standards.

## 1. Prerequisites

- Install a .NET 10 SDK compatible with the target SECSMan release; the repository's [global.json](../global.json) specifies its SDK version.
- Prepare a running SECSMan instance, a valid license, and a Tool with communication parameters configured.
- Obtain `SecsMan.Plugins.Sdk.dll` matching the deployed SECSMan version. This sample includes a copy in [lib](./lib); update the SDK, rebuild, and retest after upgrading the host.
- If the plugin uses equipment definitions, import the appropriate JSON definitions in the Tool's Configuration. EAP01 uses [SampleEAP01.json](../SecsMan.Infrastructure/Persistence/SampleData/Sample01/SampleEAP01.json); importing may overwrite existing definitions, so back them up first.

SECSMan manages the Tool's HSMS connection. Plugins send and receive through the SDK session rather than creating their own connection.

## 2. Create a project

```shell
dotnet new classlib -n MySecsManPlugin -f net10.0
cd MySecsManPlugin
```

Copy the matching SDK DLL into `lib` and use this project file. The package versions match the sample; check the target host's versions when upgrading the SDK.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <Version>1.0.0.0</Version>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="MediatR" Version="12.5.0" />
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" Version="10.0.0" />
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.0" />
    <Reference Include="SecsMan.Plugins.Sdk">
      <HintPath>lib\SecsMan.Plugins.Sdk.dll</HintPath>
    </Reference>
  </ItemGroup>
</Project>
```

Requirements and limitations:

- The DLL must contain exactly one non-abstract `ISecsManPlugin` implementation that can be instantiated with a parameterless constructor.
- Upload validation requires a four-component numeric assembly version, such as `1.0.0.0`. Use a different version for each replacement candidate; the selected plugin with the same filename and version cannot be staged as a candidate.
- The upload accepts one plugin DLL and an optional matching PDB, **not the complete build output or third-party dependencies**. The host resolves the SDK contract and host-provided dependencies; other dependencies must be resolvable in the deployment environment. Do not assume files in the local `bin` directory are uploaded. Keep dependencies simple and verify them in the target environment.
- A cross-platform assembly can be used on both Windows and Linux, provided the plugin and its dependencies support the target platform.

## 3. Implement the plugin

Replace the generated `Class1.cs` with this minimal implementation. It logs incoming primary messages and attempts to reject those requiring a reply until you implement their handlers; it is not a complete equipment protocol implementation.

```csharp
using Microsoft.Extensions.Logging;
using SecsMan.Plugins.Sdk;

namespace MySecsManPlugin;

public sealed class Plugin : ISecsManPlugin
{
    public ValueTask OnLoadedAsync(PluginContext context, CancellationToken ct)
    {
        context.Logger.LogInformation("Plugin loaded for {ToolId}", context.ToolId);
        return ValueTask.CompletedTask;
    }

    public async Task RunAsync(PluginRunningContext context, CancellationToken ct)
    {
        await foreach (var primary in context.Secs.ReceivePrimaryMessagesAsync(ct))
        {
            context.Logger.LogInformation(
                "Received {Message} ({SystemBytes})",
                primary.XMessage.Name, primary.SystemBytes);

            if (primary.ReplyExpected && !await primary.TryReplyAsync(null, ct))
                throw new IOException($"Could not reject {primary.XMessage.Name}.");
        }
    }

    public ValueTask OnUnloadingAsync(CancellationToken ct)
    {
        return ValueTask.CompletedTask;
    }
}
```

`TryReplyAsync(null, ct)` rejects an unknown message with S9F7. A real plugin should identify and validate messages and send protocol-appropriate replies. For an Active Tool receiving S6F11 with W set, the host automatically sends a successful S6F12 before delivering the message to the plugin, so the plugin cannot change that reply.

### Lifecycle and contexts

| Interface | Purpose |
| --- | --- |
| `OnLoadedAsync(PluginContext, ct)` | Called after loading; the context provides Tool ID, plugin ID, file paths, logging, and the event publisher. |
| `RunAsync(PluginRunningContext, ct)` | Runner entry point; the context provides the SECS session, logging, publisher, definition cache, and host configuration. |
| `OnUnloadingAsync(ct)` | Called before unloading; stop plugin-owned background work and release resources. |
| `DisposeAsync()` | Asynchronous resource cleanup; the interface has a default no-op implementation. |

`Name` and `Version` default to the type name and assembly version, respectively; implement the interface properties to customize them. Upload validation still uses the assembly version. Pass `ct` to asynchronous operations, end loops on Stop, and clean up background tasks. Returning or throwing from `RunAsync` does not stop the Runner: the host records the outcome and waits for another primary message before starting a new cycle. Do not assume it runs only once; use a loop like the one above for continuous reception.

## 4. Send and receive SECS messages

The SDK represents SECS XML as `XElement`: message names are `S{stream}F{function}`, and item formats include `List`, `Binary`, `ASCII`, and `U4`. For example, send S1F1 and check its reply:

```csharp
using System.Xml.Linq;

var request = new XElement("S1F1", new XAttribute("W", true));
var reply = await context.Secs.SendAsync(request, ct);
if (reply?.Name.LocalName != "S1F2")
    throw new InvalidDataException("Expected S1F2.");
```

`SendAsync` sends a primary message; it waits for a reply when W is `true`, otherwise it returns `null`. Reply to an equipment primary using that message's `TryReplyAsync`, not `SendAsync`. Only one `ReceivePrimaryMessagesAsync` receiver is allowed per session at a time.

For example, when the equipment protocol calls for a successful S6F11 acknowledgement, send S6F12 after validating the message:

```csharp
if (primary.XMessage.Name.LocalName == "S6F11" && primary.ReplyExpected)
{
    var reply = new XElement("S6F12", new XElement("Binary", "00"));
    if (!await primary.TryReplyAsync(reply, ct))
        throw new IOException("Unable to reply to S6F11.");
}
```

`Binary` contains hexadecimal bytes. A reply must use the same Stream, the next Function, and W `false`. Validate messages, choose the ACK, and reply promptly according to the equipment protocol; do not use S6F12 to reply to other messages. If the host has already replied automatically, `TryReplyAsync` may return `true` without sending another reply. See [SecsXml.cs](./SecsXml.cs) and [ReceiveMessagesStep.cs](./ReceiveMessagesStep.cs) for more examples of message construction and error handling.

## 5. Definitions, configuration, and events

Read the current Tool's definitions through `DefinitionCache`:

```csharp
var definitions = await context.DefinitionCache.GetDefinitionSetAsync(context.ToolId, ct)
    ?? throw new InvalidOperationException("Tool definitions are unavailable.");

var ceid = definitions.Ceids.FirstOrDefault(x => x.Value == 105);
var report = definitions.ReportIds.FirstOrDefault(x => x.Value == 202);
var svid = definitions.Svids.FirstOrDefault(x => x.Value == 302);
var ecid = definitions.Ecids.FirstOrDefault(x => x.Id == 3001);
var setting = definitions.CustomConfigs.FirstOrDefault(x => x.Name == "Line")?.Value;
```

The method returns `null` if the Tool is not found and throws `InvalidOperationException` for an invalid definition graph. A non-null result does not guarantee that the definitions required by your workflow exist; check them explicitly. ECID/DVID `Id` is the identifier and `Value` is configured value text. `context.Configuration` is the host configuration; do not assume the EAP01 sample reads plugin-specific settings.

Publish SDK events using `Publisher`, for example:

```csharp
using Microsoft.Extensions.Logging;
using SecsMan.Plugins.Sdk;

await context.Publisher.Publish(
    new EqpControlChangedEvent(context.ToolId, EqpControlEnum.Remote), ct);
await context.Publisher.Publish(
    new PluginLogEvent(context.ToolId, ((ISecsManPlugin)this).Version,
        LogLevel.Information, "Equipment is remote.", DateTimeOffset.UtcNow), ct);
```

This snippet belongs in an `ISecsManPlugin` instance method. Publish state events only when the equipment state has been confirmed. Dashboard event contracts in the [SDK directory](../SecsMan.Plugin.Sdk) cover equipment, LoadPort, Carrier, Control Job, Process Job, and wafer state; `PluginLogEvent` records plugin logs.

## 6. Build, upload, and run

From your project directory:

```shell
dotnet build -c Debug
```

Output is in `bin\Debug\net10.0`. In SECSMan:

1. Open the target Tool and go to **Runners → .NET Plugin**.
2. Upload the plugin DLL; optionally upload the matching PDB at the same time for debugging (100 MB maximum combined).
3. Select the plugin and click **Load**, or run it directly to have the host load the selected plugin automatically.
4. Complete Connect for Active mode or Listen/connection for Passive mode, then click **Run**.
5. Check Log View, server logs, and the Dashboard. **Stop** the Runner before unloading, switching, or deleting the current plugin.

For debugging, use a Debug build and matching PDB and attach a debugger to the SECSMan process. Plugin exceptions are logged; test cancellation, disconnects, repeated messages, timeouts, and resource cleanup against test equipment.

## 7. Hot replacement

1. Set a different four-component assembly version, then build and test the new plugin.
2. With a plugin already selected for the Tool, upload the new DLL (and optional PDB) in **Hot Replacement** as a candidate.
3. The current plugin publishes an event at a business-safe point:

   ```csharp
   await context.Publisher.Publish(
       new PluginReplacementRequestedEvent(
           context.ToolId, ((ISecsManPlugin)this).Version,
           "CarrierRemoved", DateTimeOffset.UtcNow), ct);
   ```

4. If a candidate exists and the request is accepted, the host ends the current primary message stream. Finish the current message and let `RunAsync` return promptly; the host cancels the cycle after an approximately 10-second grace period. Unprocessed queued messages remain available to the new plugin.
5. The host unloads the old plugin and loads and runs the candidate; if loading fails, it attempts to restore the old plugin. Check the replacement status and logs. With no candidate, the request is ignored and the current plugin continues running.

Replacement does not restart SECSMan or deliberately recreate the HSMS connection. Design safe points and state recovery yourself, and test replacement and rollback; do not assume in-memory state migrates automatically.

## 8. EAP01 sample and verification

- [SamplePlugin.cs](./SamplePlugin.cs): loading, initialization, and continuous reception.
- [InitializeEquipmentStep.cs](./InitializeEquipmentStep.cs): communication, report, and event initialization.
- [ReceiveMessagesStep.cs](./ReceiveMessagesStep.cs) and [CollectionEvent.cs](./CollectionEvent.cs): S5F1/S6F11 handling and event decoding.
- [CarrierWorkflowStep.cs](./CarrierWorkflowStep.cs) and other `*Step.cs` files: Carrier, Process Job, and Control Job workflow; request replacement on CarrierRemoved.
- [WorkflowContext.cs](./WorkflowContext.cs) and [Constants.cs](./Constants.cs): sample state, fixed business parameters, and IDs. The sample uses LoadPort 1, capacity 25, and recipe `PP01`; adapt it for the actual equipment.

Initialization clears and redefines equipment reports and disables then re-enables events. Confirm that these operations are appropriate for the equipment before running it.

Build the sample from this directory:

```shell
dotnet build
dotnet build -p:SecsManSdkPath="C:\path\to\SecsMan.Plugins.Sdk.dll"
```

The second command is optional and specifies a matching SDK. The default DLL is `bin\Debug\net10.0\SecsMan.Plugins.Sample.EAP01.dll`.

From the repository root, run these commands to verify the sample against its SML scenario and selected failure paths. This does not replace integration testing with actual equipment:

```shell
cd scripts
dotnet run verify-sample-plugin.cs --no-cache
```

### Troubleshooting

- **Upload or load fails:** check the four-component assembly version, the single instantiable plugin type, SDK/host versions, dependencies, and server logs.
- **No business response:** check the Tool connection, Runner state, equipment message format, and definitions. Once `RunAsync` ends, a new primary message is required to start another cycle.
- **Equipment times out waiting for a reply:** check W, timing, and reply Stream/Function; inspect SECS logs and the automatic S6F12 behavior.
- **Dashboard does not update:** confirm that the plugin publishes the appropriate SDK events after state changes and that the Tool configuration matches the messages.
