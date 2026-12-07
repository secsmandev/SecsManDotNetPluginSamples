namespace SecsMan.Plugins.Sample.EAP01;

internal sealed class InitializeEquipmentStep
{
    public async Task RunAsync(WorkflowContext workflow, CancellationToken ct)
    {
        var establish = Items(await workflow.SendAsync("S1F13", "S1F14", List(), ct), 2);
        Ack(establish[0], 0);
        Items(establish[1]);
        Ack(await workflow.SendAsync("S1F17", "S1F18", null, ct), 0, 2);
        Ack(await workflow.SendAsync("S2F33", "S2F34", List(U4(0), List()), ct), 0);

        (ushort Id, uint[] Svids)[] reportDefinitions =
        [
            (201, [Svids.LoadPortId]),
            (202, [Svids.CarrierId]),
            (203, [Svids.SlotMap]),
            (204, [Svids.SlotMapStatus]),
            (205, [Svids.CJobId]),
            (206, [Svids.PJobId]),
            (207, [Svids.LoadPortAceessMode]),
            (210, [Svids.LoadPortNumber, Svids.PodId, Svids.MaskId, Svids.BarId, Svids.ReticleId]),
            (211, [Svids.Pod1]),
            (212, [Svids.Pod2]),
            (213, [Svids.B1])
        ];
        var reports = reportDefinitions.Select(report => List(U2(report.Id), List(report.Svids.Select(U4).ToArray())));
        Ack(await workflow.SendAsync("S2F33", "S2F34",
            List(U4(0), new XElement("List", reports)), ct), 0);
        (uint Id, ushort[] Reports)[] eventDefinitions =
        [
            (Ceids.CarrierPlaced, [201]),
            (Ceids.CarrierRemoved, [201]),
            (Ceids.CarrierClamped, [201]),
            (Ceids.CarrierUnclamped, [201]),
            (Ceids.CarrierInstantiated, [201]),
            (Ceids.CIDRead, [201, 202]),
            (Ceids.CIDReadFail, [201, 202]),
            (Ceids.CarrierCancelled, [201, 202]),
            (Ceids.SlotMapAvailable, [201, 202, 203, 204]),
            (Ceids.SlotMapVerificationOk, [201, 202]),
            (Ceids.CancelCarrier, [201, 202]),
            (Ceids.CarrierComplete, [201, 202]),
            (Ceids.ReadyToUnload, [201, 202]),
            (Ceids.CJobQueued, [205]),
            (Ceids.CJobQueuedToSelected, [205]),
            (Ceids.CJobSelectedToExecuting, [205]),
            (Ceids.CJobExecutingToCompleted, [205]),
            (Ceids.PJobSettingUpToProcessing, [206]),
            (Ceids.PJobStartedToProcessing, [206]),
            (Ceids.PJobProcessingToCompleted, [206]),
            (Ceids.Pod1_ALU_Up, [211]),
            (Ceids.RobotPutMaskOnPod1, [210, 211]),
            (Ceids.Pod2_ALU_Up, [212]),
            (Ceids.RobotPutMaskOnPod2, [210, 212]),
            (Ceids.RobotPutMaskOnBox1, [210, 213]),
            (Ceids.LoadPortAccessModeChanged, [201, 207])
        ];
        var links = eventDefinitions.Select(evt => List(U4(evt.Id), List(evt.Reports.Select(U2).ToArray())));
        Ack(await workflow.SendAsync("S2F35", "S2F36",
            List(U4(0), new XElement("List", links)), ct), 0);
        Ack(await workflow.SendAsync("S2F37", "S2F38", List(Bool(false), List()), ct), 0);
        Ack(await workflow.SendAsync("S2F37", "S2F38", List(Bool(true), List()), ct), 0);
        await workflow.RequireRemoteAsync(false, ct);
        Success(await workflow.SendAsync("S3F27", "S3F28", List(U1(1), List(U1(1))), ct));
    }
}
