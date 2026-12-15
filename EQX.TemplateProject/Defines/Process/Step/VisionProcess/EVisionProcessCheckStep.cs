namespace EQX.TemplateProject.Defines.Process.Step.VisionProcess
{
    public enum EVisionProcessCheckStep
    {
        Start,
        FlagTranserREQInspect,

        ImageGrab1,
        ImageGrab1_Wait,
        VisionInspect1,
        VisionInspect1_Wait,
        VisionRetryCheck1,
        ResultUpdate1,

        ImageGrab2,
        ImageGrab2_Wait,
        VisionInspect2,
        VisionInspect2_Wait,
        VisionRetryCheck2,
        ResultUpdate2,

        Vision_CheckDone,
        Vision_ClearFlags,
        End,
    }
}
