using EQX.Core.Common;
using EQX.Core.InOut;
using EQX.Core.Sequence;
using EQX.Core.Vision;
using EQX.Core.Vision.Algorithms;
using EQX.Core.Vision.Grabber;
using EQX.InOut.Virtual;
using EQX.Process;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Defines.Process.Step.VisionProcess;
using EQX.TemplateProject.Defines.Vision;
using EQX.TemplateProject.Recipe;
using EQX.Vision.Algorithms;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using System.Windows;
using System.Windows.Media.Imaging;

namespace EQX.TemplateProject.Process
{
    public class VisionProcess : ProcessBase<ESequence>
    {
        #region Privates
        private const int VisionTimeoutMs = 10000;

        private readonly Devices _devices;
        private readonly VirtualIO _virtualIO;
        private readonly RecipeList _recipeList;
        private readonly CVisionAlignResults _visionAlignResults;
        private readonly IVisionFlowRepository _visionFlowRepository;
        private readonly ICamera? _camera;

        private IVisionFlow? _activeFlow;
        private GrabData? _grabData;
        private int RetryCount;

        private CommonRecipe Recipe => _recipeList.CommonRecipe;
        private IVisionFlow? Flow1 => _visionFlowRepository.GetAll()
            .FirstOrDefault(f => string.Equals(f.Name, "Picker 1", StringComparison.OrdinalIgnoreCase));
        private IVisionFlow? Flow2 => _visionFlowRepository.GetAll()
            .FirstOrDefault(f => string.Equals(f.Name, "Picker 2", StringComparison.OrdinalIgnoreCase));
        #endregion

        #region Flags
        private IDInputDevice VirtualInput => _virtualIO.VisionProcessInput;
        private IDOutputDevice VirtualOutput => _virtualIO.VisionProcessOutput;
        private bool FlagTransferRequestVisionInspect1
        {
            get { return VirtualInput[(int)EVisionProcessInput.TRANSFER_REQ_INSPECT1]; }
        }
        private bool FlagTransferRequestVisionInspect2
        {
            get { return VirtualInput[(int)EVisionProcessInput.TRANSFER_REQ_INSPECT2]; }
        }
        private bool FlagVisionInspect1Done
        {
            set { VirtualOutput[(int)EVisionProcessOutput.VISION_INSPECT1_DONE] = value; }
        }
        private bool FlagVisionInspect2Done
        {
            set { VirtualOutput[(int)EVisionProcessOutput.VISION_INSPECT2_DONE] = value; }
        }
        #endregion

        #region Constructor
        public VisionProcess(Devices devices,
            VirtualIO virtualIO,
            RecipeList recipeList,
            CVisionAlignResults visionAlignResults,
            IVisionFlowRepository visionFlowRepository,
            ICamera? camera = null)
        {
            _devices = devices;
            _virtualIO = virtualIO;
            _recipeList = recipeList;
            _visionAlignResults = visionAlignResults;
            _visionFlowRepository = visionFlowRepository;
            _camera = camera;
        }
        #endregion
        #region Override Methods
        public override bool ProcessOrigin()
        {
            switch ((EVisionProcessOriginStep)Step.OriginStep)
            {
                case EVisionProcessOriginStep.Start:
                    Log.Debug("VisionProcess Origin Start");
                    Step.OriginStep++;
                    break;
                case EVisionProcessOriginStep.End:
                    ProcessStatus = EProcessStatus.OriginDone;
                    Log.Debug("Vision Origin Done");
                    Step.OriginStep++;
                    break;
            }
            return true;
        }
        public override bool ProcessToRun()
        {
            switch ((EVisionProcessToRunStep)Step.ToRunStep)
            {
                case EVisionProcessToRunStep.Start:
                    Log.Debug("To Run Start");
                    Step.ToRunStep++;
                    break;
                case EVisionProcessToRunStep.Clear_Flags:
                    ClearFlags();
                    Log.Debug("Clear Flags");
                    Step.ToRunStep++;
                    break;
                case EVisionProcessToRunStep.End:
                    Log.Debug("To Run End");
                    Step.ToRunStep++;
                    ProcessStatus = EProcessStatus.ToRunDone;
                    break;
            }
            return true;
        }

        public override bool ProcessRun()
        {
            switch (Sequence)
            {
                case ESequence.Stop:
                    Wait(50);
                    break;
                case ESequence.Ready:
                    Sequence_Ready();
                    break;
                case ESequence.AutoRun:
                    Sequence_AutoRun();
                    break;
                case ESequence.Inspect:
                    Sequence_VisionCheck();
                    break;
                default:
                    Sequence = ESequence.Stop;
                    break;
            }
            return true;
        }
        #endregion

        #region Private Methods
        private void ClearFlags()
        {
            if (_virtualIO?.VisionProcessOutput is MappableOutputDevice<EVisionProcessOutput> output)
            {
                output.ClearOutputs();
            }
        }

        private void UpdateAlignResult(IVisionFlow? flow, VisionAlignResult target)
        {
            BitmapSource? preview = null;
            double x = 0, y = 0, t = 0;
            EVisionJudge judge = EVisionJudge.OK;

            if (flow != null)
            {
                var keys = flow.Outputs?.Keys;
                double scale = _recipeList.VisionRecipe.UnderVision_PixelSize > 0
                    ? _recipeList.VisionRecipe.UnderVision_PixelSize / 1000.0
                    : 1.0;

                x = keys?.FirstOrDefault(k => k.Key == "OffsetX_px")?.Value is double ox && double.IsFinite(ox) ? ox * scale : 0;
                y = keys?.FirstOrDefault(k => k.Key == "OffsetY_px")?.Value is double oy && double.IsFinite(oy) ? oy * scale : 0;
                t = keys?.FirstOrDefault(k => k.Key == "Rotation_deg")?.Value is double rot && double.IsFinite(rot) ? rot : 0;
                judge = keys?.FirstOrDefault(k => k.Key == "IsValidResult")?.Value is true ? EVisionJudge.OK : EVisionJudge.NG;

                if (keys?.FirstOrDefault(k => k.Key == "AnnotatedImage")?.Value is Mat annotated && !annotated.IsDisposed && !annotated.Empty())
                    preview = annotated.ToBitmapSource();
                else if (keys?.FirstOrDefault(k => k.Type == typeof(Mat))?.Value is Mat mat && !mat.IsDisposed && !mat.Empty())
                    preview = mat.ToBitmapSource();
                else if (keys?.FirstOrDefault(k => k.Type == typeof(Image8Grey))?.Value is Image8Grey gray && !gray.IsDisposed && gray.Width > 0)
                {
                    using var grayMat = gray.ToMat();
                    preview = grayMat.ToBitmapSource();
                }
            }
            else if (_grabData?.ImageBuffer != null)
            {
                using var mat = new Mat(_grabData.Height, _grabData.Width, MatType.CV_8UC1);
                mat.SetArray(_grabData.ImageBuffer);
                preview = mat.ToBitmapSource();
            }

            preview?.Freeze();
            target.X = x;
            target.Y = y;
            target.T = t;
            target.Judge = judge;
            target.NGMessage = judge == EVisionJudge.OK ? string.Empty : "Vision NG";
            Application.Current?.Dispatcher.BeginInvoke(() => target.UpdatePreview(preview, x, y, t, judge, target.ImageName));
        }
        #endregion

        #region Sequences
        private void Sequence_Ready()
        {
            switch ((EVisionProcessReadyStep)Step.RunStep)
            {
                case EVisionProcessReadyStep.Start:
                    Log.Debug("Vision Ready");
                    if (Recipe.SkipVisionCheck)
                    {
                        Sequence = ESequence.Stop;
                        break;
                    }
                    Step.RunStep++;
                    break;
                case EVisionProcessReadyStep.CheckCameraConnection:
                    Log.Debug("Check Camera Connection");
                    if (_camera == null)
                    {
                        RaiseAlarm(EAlarm.VisionCameraNotConfigured);
                        break;
                    }
                    if (!_camera.IsConnected)
                    {
                        RaiseAlarm(EAlarm.VisionCameraDisconnected);
                        break;
                    }
                    Step.RunStep++;
                    break;
                case EVisionProcessReadyStep.End:
                    Log.Debug("Vision Ready Done");
                    Sequence = ESequence.Stop;
                    break;
            }
        }
        private void Sequence_AutoRun()
        {
            switch ((EVisionProcessAutoRunStep)Step.RunStep)
            {
                case EVisionProcessAutoRunStep.Start:
                    Log.Debug("Vision AutoRun Start");
                    Step.RunStep++;
                    break;
                case EVisionProcessAutoRunStep.WaitTransferRequest:
                    if (!FlagTransferRequestVisionInspect1 && !FlagTransferRequestVisionInspect2)
                    {
                        Wait(50);
                        break;
                    }
                    Log.Debug("Transfer Request");
                    Step.RunStep++;
                    break;
                case EVisionProcessAutoRunStep.End:
                    Sequence = ESequence.Inspect;
                    break;
            }
        }

        private void Sequence_VisionCheck()
        {
            switch ((EVisionProcessCheckStep)Step.RunStep)
            {
                case EVisionProcessCheckStep.Start:
                    Log.Debug("Vision Check Start");
                    _visionAlignResults.Reset();
                    RetryCount = 0;
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.FlagTranserREQInspect:
                    if (!FlagTransferRequestVisionInspect1 && !FlagTransferRequestVisionInspect2)
                    {
                        Wait(50);
                        break;
                    }
                    Log.Debug("Transfer Request Inspect");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ImageGrab1:
                    if (Recipe.SkipCylinder1 || !FlagTransferRequestVisionInspect1)
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab2;
                        break;
                    }
                    if (_camera?.IsConnected != true)
                    {
                        RaiseAlarm(EAlarm.VisionCameraDisconnected);
                        break;
                    }
                    _grabData = _camera.GrabSingle();
                    Log.Debug($"Image Grab 1 ({_grabData.Width}x{_grabData.Height})");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ImageGrab1_Wait:
                    if (_grabData?.ImageBuffer == null)
                    {
                        RaiseAlarm(EAlarm.ImageGrabTimeOut);
                        break;
                    }
                    Log.Debug("Image Grab 1 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect1:
                    _activeFlow = Flow1;
                    if (_activeFlow != null)
                    {
                        if (_activeFlow.VisionTools.OfType<GrabTool>().FirstOrDefault() is { } grab1 && _camera != null)
                        {
                            grab1.Camera = _camera;
                            grab1.Parameters["IsUseCamera"] = true;
                            grab1.Parameters["IsUseDataBase"] = false;
                        }
                        _ = _activeFlow.RunAsync(VisionTimeoutMs);
                        Wait(VisionTimeoutMs + 1000, () => _activeFlow.State != ERunState.Running);
                    }
                    Log.Debug("Vision Inspect 1");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect1_Wait:
                    if (_activeFlow != null && (WaitTimeOutOccurred || _activeFlow.State != ERunState.Done))
                    {
                        RaiseAlarm(EAlarm.VisionInspectTimeOut);
                        break;
                    }
                    UpdateAlignResult(_activeFlow, _visionAlignResults.VisionAlignResult1);
                    Log.Debug("Vision Inspect 1 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionRetryCheck1:
                    if (_visionAlignResults.VisionAlignResult1.Judge == EVisionJudge.NG &&
                        RetryCount < _recipeList.VisionRecipe.RetryCount)
                    {
                        RetryCount++;
                        Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab1;
                        break;
                    }
                    Log.Debug("Vision Retry Check 1");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ResultUpdate1:
                    var judge1 = _visionAlignResults.VisionAlignResult1.Judge;
                    Application.Current?.Dispatcher.BeginInvoke(() => _visionAlignResults.RecordJudge(judge1));
                    FlagVisionInspect1Done = true;
                    RetryCount = 0;
                    Log.Debug($"Result Update 1 ({judge1})");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ImageGrab2:
                    if (Recipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.Vision_CheckDone;
                        break;
                    }
                    if (!FlagTransferRequestVisionInspect2)
                    {
                        Wait(20);
                        break;
                    }
                    if (_camera == null || !_camera.IsConnected)
                    {
                        RaiseAlarm(EAlarm.VisionCameraDisconnected);
                        break;
                    }
                    _grabData = null;
                    try
                    {
                        _grabData = _camera.GrabSingle();
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"Image Grab 2 failed: {ex.Message}", ex);
                        RaiseAlarm(EAlarm.ImageGrabTimeOut);
                        break;
                    }
                    Log.Debug($"Image Grab 2 ({_grabData.Width}x{_grabData.Height})");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ImageGrab2_Wait:
                    if (_grabData?.ImageBuffer == null)
                    {
                        RaiseAlarm(EAlarm.ImageGrabTimeOut);
                        break;
                    }
                    Log.Debug("Image Grab 2 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect2:
                    _activeFlow = Flow2;
                    if (_activeFlow != null)
                    {
                        if (_activeFlow.VisionTools.OfType<GrabTool>().FirstOrDefault() is { } grab2 && _camera != null)
                        {
                            grab2.Camera = _camera;
                            grab2.Parameters["IsUseCamera"] = true;
                            grab2.Parameters["IsUseDataBase"] = false;
                        }
                        _ = _activeFlow.RunAsync(VisionTimeoutMs);
                        Wait(VisionTimeoutMs + 1000, () => _activeFlow.State != ERunState.Running);
                    }
                    Log.Debug("Vision Inspect 2");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect2_Wait:
                    if (_activeFlow != null && (WaitTimeOutOccurred || _activeFlow.State != ERunState.Done))
                    {
                        Log.Error("Vision Inspect 2 timeout");
                        RaiseAlarm(EAlarm.VisionInspectTimeOut);
                        break;
                    }
                    UpdateAlignResult(_activeFlow, _visionAlignResults.VisionAlignResult2);
                    Log.Debug("Vision Inspect 2 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionRetryCheck2:
                    if (_visionAlignResults.VisionAlignResult2.Judge == EVisionJudge.NG &&
                        RetryCount < _recipeList.VisionRecipe.RetryCount)
                    {
                        RetryCount++;
                        Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab2;
                        break;
                    }
                    Log.Debug("Vision Retry Check 2");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ResultUpdate2:
                    var judge2 = _visionAlignResults.VisionAlignResult2.Judge;
                    Application.Current?.Dispatcher.BeginInvoke(() => _visionAlignResults.RecordJudge(judge2));
                    FlagVisionInspect2Done = true;
                    RetryCount = 0;
                    Log.Debug($"Result Update 2 ({judge2})");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.Vision_CheckDone:
                    Log.Debug("Vision Check Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.Vision_ClearFlags:
                    if (FlagTransferRequestVisionInspect1 || FlagTransferRequestVisionInspect2)
                    {
                        Wait(20);
                        break;
                    }
                    ClearFlags();
                    Log.Debug("Vision Clear Flag");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.End:
                    if (Parent?.Sequence != ESequence.AutoRun)
                    {
                        Sequence = ESequence.Stop;
                        break;
                    }
                    Log.Debug("Vision End");
                    Sequence = ESequence.AutoRun;
                    break;
            }
        }
        #endregion
    }
}
