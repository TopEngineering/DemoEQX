using EQX.Core.Common;
using EQX.Core.InOut;
using EQX.Process;
using EQX.Core.Sequence;
using EQX.Core.Vision;
using EQX.Core.Vision.Algorithms;
using EQX.Core.Vision.Grabber;
using EQX.InOut.Virtual;
using EQX.TemplateProject.Defines.Process.Step.VisionProcess;
using System.Diagnostics;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Cylinder;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Recipe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EQX.TemplateProject.Defines.Vision;
using EQX.Vision.Algorithms;
using EQX.Vision.Algorithms.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using OpenCvSharp;
using System.IO;
using EQX.TemplateProject.Services;

namespace EQX.TemplateProject.Process
{
    public class VisionProcess : ProcessBase<ESequence>
    {
        #region private
        private readonly Devices _devices;
        private readonly VirtualIO _virtualIO;
        private readonly RecipeList _recipeList;
        private readonly CVisionAlignResults _visionAlignResults;
        VisionAlignResult result;

        private readonly ICamera? _camera;
        private readonly IVisionFlow? _flow;
        private ECylinder CurrentCylinder = ECylinder.PickHead1;
        private readonly Stopwatch _timer = new();
        private int RetryCount;
        private CommonRecipe Recipe => _recipeList.CommonRecipe;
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
        #region IsBool
        private bool IsCurrentHeadSkipped => CurrentCylinder switch
        {
            ECylinder.PickHead1 => Recipe.SkipCylinder1,
            ECylinder.PickHead2 => Recipe.SkipCylinder2,
            _ => false,
        };
        #endregion
        #region Constructors
        public VisionProcess(Devices devices, VirtualIO virtualIO, RecipeList recipeList,CVisionAlignResults visionAlignResults,
            ICamera? camera = null, IVisionFlow? flow = null)
        {
            _devices = devices;
            _virtualIO = virtualIO;
            _recipeList = recipeList;
            _visionAlignResults = visionAlignResults;
            _camera = camera;
            _flow = flow;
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
            return base.ProcessToRun();
        }
        public override bool ProcessRun()
        {
            switch(Sequence)
            {
                case ESequence.Stop:
                    if (FlagTransferRequestVisionInspect1 || FlagTransferRequestVisionInspect2)
                        Sequence = ESequence.Inspect;
                    else Wait(50);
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
#if !SIMULATION
                    if (_camera == null || _flow == null)
                    {
                        RaiseAlarm(EAlarm.VisionCameraNotConfigured);
                        break;
                    }
                    if (!_camera.IsConnected)
                    {
                        RaiseAlarm(EAlarm.VisionCameraDisconnected);
                        break;
                    }
#endif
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
        switch((EVisionProcessAutoRunStep)Step.RunStep)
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
                case EVisionProcessCheckStep.SetCurrentHead:
                    CurrentCylinder = ECylinder.PickHead1;
                    if (!Recipe.SkipCylinder1)
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab;
                        break;
                    }
                        Step.RunStep = (int)EVisionProcessCheckStep.UpdateCurrentHead;
                        break;
                case EVisionProcessCheckStep.ImageGrab:
                    if ((CurrentCylinder == ECylinder.PickHead1 && !FlagTransferRequestVisionInspect1) ||
                        (CurrentCylinder == ECylinder.PickHead2 && !FlagTransferRequestVisionInspect2))
                    {
                        Wait(20);
                        break;
                    }
                    Log.Debug("Image Grab");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ImageGrab_Wait:
                    if (CurrentCylinder == ECylinder.PickHead1)
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.VisionInspect1;
                    }
                    else
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.VisionInspect2;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.ImageGrabTimeOut);
                        break;
                    }
#endif
                    Log.Debug("Image Grab Done");
                    break;
                case EVisionProcessCheckStep.VisionInspect1:
                    if (Recipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Log.Debug("Vision Inspect 1");
#if SIMULATION
                    StartSimulationInspect(ECylinder.PickHead1);
#endif
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect1_Wait:
                    if (Recipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.VisionInspectTimeOut);
                        break;
                    }
#endif
#if SIMULATION
                    _visionAlignResults.VisionAlignResult1.Judge = EVisionJudge.OK;
#endif
                    Log.Debug("Vision Inspect 1 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect2:
                    if (CurrentCylinder == ECylinder.PickHead1)
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.VisionRetryCheck;
                        break;
                    }
                    if (Recipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Log.Debug("Vision Inspect 2");
#if SIMULATION
                    StartSimulationInspect(ECylinder.PickHead2);
#endif
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionInspect2_Wait:
                    if (Recipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        Log.Error("Vision Inspect 2 timeout");
                        RaiseAlarm(EAlarm.VisionInspectTimeOut);
                        break;
                    }
#endif
#if SIMULATION
                    _visionAlignResults.VisionAlignResult2.Judge = EVisionJudge.OK;
#endif
                    Log.Debug("Vision Inspect 2 Done");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.VisionRetryCheck:
                    if (CurrentCylinder == ECylinder.PickHead1)
                        result = _visionAlignResults.VisionAlignResult1;
                    else
                        result = _visionAlignResults.VisionAlignResult2;
                    if (result.Judge == EVisionJudge.OK)
                    {
                        Step.RunStep++;
                        break;
                    }
                    else if (result.Judge == EVisionJudge.NG)
                    {
                        if (RetryCount < _recipeList.VisionRecipe.RetryCount)
                        {
                            RetryCount++;
                            Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab;
                            break;
                        }
                            Log.Debug("Vision Result NG");
                            Step.RunStep++;
                            break;
                    }    
                    Log.Debug("Vision Retry Check");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.ResultUpdate:
                    if (CurrentCylinder == ECylinder.PickHead1)
                        FlagVisionInspect1Done = true;
                    else
                        FlagVisionInspect2Done = true;
                    Log.Debug("Result Update");
                    Step.RunStep++;
                    break;
                case EVisionProcessCheckStep.UpdateCurrentHead:
                    if (CurrentCylinder == ECylinder.PickHead1 && !Recipe.SkipCylinder2)
                    {
                        CurrentCylinder = ECylinder.PickHead2;
                        RetryCount = 0;
                        Log.Debug($"Under Vision Start");
                        Step.RunStep = (int)EVisionProcessCheckStep.ImageGrab;
                    }
                    else
                    {
                        Step.RunStep = (int)EVisionProcessCheckStep.Vision_CheckDone;
                    }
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
                    ((MappableOutputDevice<EVisionProcessOutput>)VirtualOutput).ClearOutputs();
                    FlagVisionInspect1Done = false;
                    FlagVisionInspect2Done = false;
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

        #region Simulation Vision Helpers
#if SIMULATION
        private const int FlowTimeoutMs = 10000;
        private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
            { ".bmp", ".jpg", ".jpeg", ".png", ".tif", ".tiff" };

        private void StartSimulationInspect(ECylinder head)
        {
            if (Recipe.SkipVisionCheck) return;
            try
            {
                var flow = ResolveFlowForHead(head);
                string image = PrepareGrabTool(flow);
                _ = flow.RunAsync(FlowTimeoutMs);
                Wait(FlowTimeoutMs, () => flow.State != ERunState.Running);
                Log.Info($"Simulation image source: {flow.Name} | {image}");
            }
            catch (Exception ex)
            {
                Log.Error($"Could not load the simulation image for {head}.", ex);
            }
        }

        private IVisionFlow ResolveFlowForHead(ECylinder head)
        {
            var services = App.AppHost?.Services
                ?? throw new InvalidOperationException("Application services are not available.");
            var repository = services.GetRequiredService<IVisionFlowRepository>();
            var flows = repository.GetAll();
            if (!flows.Any())
            {
                var configuration = services.GetRequiredService<IConfiguration>();
                var selector = services.GetRequiredService<RecipeSelector>();
                string? root = configuration["Folders:RecipeFolder"];
                string? recipe = selector.RecipeSetting?.CurrentRecipe;
                var loaded = new List<IVisionFlow>();
                if (!string.IsNullOrWhiteSpace(root) && !string.IsNullOrWhiteSpace(recipe))
                {
                    foreach (string name in new[] { "Picker 1", "Picker 2" })
                    {
                        string path = Path.Combine(root, recipe, "VisionFlow", name.Replace(" ", "") + ".json");
                        if (!File.Exists(path)) continue;
                        try
                        {
                            var flow = SerializeHelper.LoadVisionFlow(path);
                            if (flow is VisionFlow editable) editable.Name = name;
                            loaded.Add(flow);
                        }
                        catch (Exception ex) { Log.Error($"Could not load vision flow '{name}'.", ex); }
                    }
                }
                if (loaded.Count > 0) repository.Init(loaded);
                flows = repository.GetAll();
                if (!flows.Any() && _flow != null) return _flow;
            }

            string expected = head == ECylinder.PickHead1 ? "Picker 1" : "Picker 2";
            return flows.FirstOrDefault(f => string.Equals(f.Name, expected, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No vision flow configured for {expected}.");
        }

        private static string PrepareGrabTool(IVisionFlow flow)
        {
            var grab = flow.VisionTools.OfType<GrabTool>().FirstOrDefault()
                ?? throw new InvalidOperationException($"Flow '{flow.Name}' has no GrabTool.");
            grab.Parameters["IsUseCamera"] = false;
            grab.Parameters["IsUseDataBase"] = true;
            grab.Parameters["ReadMode"] = ImreadModes.Grayscale;
            VisionImageFiles.PrepareSource(grab);

            if (Convert.ToBoolean(grab.Parameters["IsUseFolder"]))
            {
                string folder = Convert.ToString(grab.Parameters["FolderPath"]) ?? string.Empty;
                var files = Directory.Exists(folder)
                    ? Directory.EnumerateFiles(folder)
                        .Where(f => ImageExtensions.Contains(Path.GetExtension(f)))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray()
                    : Array.Empty<string>();
                if (files.Length == 0) throw new InvalidOperationException($"No images in folder '{folder}'.");
                int index = Convert.ToInt32(grab.Parameters["FolderIndex"]);
                return Path.GetFileName(files[((index % files.Length) + files.Length) % files.Length]);
            }

            string path = Convert.ToString(grab.Parameters["ImagePath"]) ?? string.Empty;
            if (!File.Exists(path)) throw new FileNotFoundException("No valid simulation image configured.", path);
            return Path.GetFileName(path);
        }
#endif
        #endregion
    }
}
