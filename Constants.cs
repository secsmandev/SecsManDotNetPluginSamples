namespace SecsMan.Plugins.Sample.EAP01;

internal static class Ceids
{
    public const uint CarrierPlaced = 104;
    public const uint CarrierRemoved = 105;
    public const uint ReadyToUnload = 106;
    public const uint CarrierInstantiated = 107;
    public const uint CIDRead = 108;
    public const uint CIDReadFail = 109;
    public const uint CarrierCancelled = 110;
    public const uint CarrierClamped = 111;
    public const uint CarrierUnclamped = 112;
    public const uint CarrierComplete = 113;
    public const uint SlotMapAvailable = 114;
    public const uint SlotMapVerificationOk = 115;
    public const uint CancelCarrier = 116;
    public const uint PJobSettingUpToProcessing = 117;
    public const uint PJobStartedToProcessing = 118;
    public const uint PJobProcessingToCompleted = 119;
    public const uint LoadPortAccessModeChanged = 120;
    public const uint CJobQueued = 121;
    public const uint CJobQueuedToSelected = 122;
    public const uint CJobSelectedToExecuting = 123;
    public const uint CJobExecutingToCompleted = 124;
    public const uint Pod1_ALU_Up = 125;
    public const uint RobotPutMaskOnPod1 = 126;
    public const uint Pod2_ALU_Up = 127;
    public const uint RobotPutMaskOnPod2 = 128;
    public const uint RobotPutMaskOnBox1 = 129;
}

internal static class Svids
{
    public const uint LoadPortId = 301;
    public const uint CarrierId = 302;
    public const uint SlotMap = 303;
    public const uint SlotMapStatus = 304;
    public const uint CJobId = 305;
    public const uint PJobId = 306;
    public const uint LoadPortAceessMode = 307;
    public const uint LoadPortNumber = 310;
    public const uint PodId = 311;
    public const uint MaskId = 312;
    public const uint BarId = 313;
    public const uint ReticleId = 314;
    public const uint Pod1 = 315;
    public const uint Pod2 = 316;
    public const uint B1 = 317;
    public const uint ControlState = 318;
    public const uint CJobSpace = 319;
}
