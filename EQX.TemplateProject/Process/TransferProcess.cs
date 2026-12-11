using EQX.TemplateProject.MVVM.Models;
using EQX.Core.InOut;
using EQX.Core.Motion;
using EQX.Core.Sequence;
using EQX.Process;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Defines.Process.Step.TransferProcess;
using EQX.TemplateProject.Recipe;
using EQX.TemplateProject.Defines.Cylinder;
using EQX.Core.Vision;
using EQX.TemplateProject.Defines.Vision;
using System.Diagnostics.Eventing.Reader;
using EQX.TemplateProject.Defines.Process.Step.VisionProcess;
using EQX.Core.Units;
using EQX.TemplateProject.Defines.Devices.Tray;

namespace EQX.TemplateProject.Process
{
    public class TransferProcess : ProcessBase<ESequence>
    {
        #region Privates
        private readonly Devices _devices;
        private readonly VirtualIO _virtualIO;
        private readonly RecipeList _recipeList;
        private readonly TrayData _trayData;
        private readonly CVisionAlignResults _visionAlignResults;
        private double _placeX;
        private double _placeY;
        VisionAlignResult visionResult;
        private ECylinder CurrentCylinder = ECylinder.PickHead1;
        private bool _resumePlace;
        private bool _pickHead1Done;
        private bool _pickHead2Done;
        private bool _placeHead1Done;
        private bool _placeHead2Done;

        private IMotion XAxis => _devices.Motions.TransferXAxis;
        private IMotion YAxis => _devices.Motions.TransferYAxis;
        private IMotion ZAxis => _devices.Motions.TransferZAxis;
        private ICylinder Cylinder1 => _devices.Cylinders.TransferCylinder1;
        private ICylinder Cylinder2 => _devices.Cylinders.TransferCylinder2;
        #endregion

        #region Flags
        private IDInputDevice VirtualInput => _virtualIO.TransferProcessInput;
        private IDOutputDevice VirtualOutput => _virtualIO.TransferProcessOutput;
        private bool FlagTransferRequestPickCell
        {
            get => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQUEST_PICK_CELL];
            set => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQUEST_PICK_CELL] = value;
        }
        private bool FlagTransferRequestPlaceCell
        {
            get => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQUEST_PLACE_CELL];
            set => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQUEST_PLACE_CELL] = value;
        }
        private bool FlagTransferPickDone
        {
            get => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_PICK_DONE];
            set => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_PICK_DONE] = value;
        }
        private bool FlagTransferPlaceDone
        {
            get => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_PLACE_DONE];
            set => VirtualOutput[(int)ETransferProcessOutput.TRANSFER_PLACE_DONE] = value;
        }
        private bool FlagTrayPickCellReady
        {
            get => VirtualInput[(int)ETransferProcessInput.TRAY_PICK_CELL_READY];
        }
        private bool FlagTrayPlaceCellReady
        {
            get => VirtualInput[(int)ETransferProcessInput.TRAY_PLACE_CELL_READY];
        }
        private bool FlagTrayPickDone
        {
            get => VirtualInput[(int)ETransferProcessInput.TRAY_PICK_DONE];
        }
        private bool FlagTrayPlaceDone
        {
            get => VirtualInput[(int)ETransferProcessInput.TRAY_PLACE_DONE];
        }
        private bool FlagRequestVisionInspect1
        {
            set { VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQ_INSPECT1] = value; }
        }
        private bool FlagRequestVisionInspect2
        {
            set { VirtualOutput[(int)ETransferProcessOutput.TRANSFER_REQ_INSPECT2] = value; }
        }
        private bool FlagVisionInspect1Done
        {
            get { return VirtualInput[(int)ETransferProcessInput.VISION_INSPECT1_DONE]; }
        }
        private bool FlagVisionInspect2Done
        {
            get { return VirtualInput[(int)ETransferProcessInput.VISION_INSPECT2_DONE]; }
        }
        #endregion

        #region Constructor
        public TransferProcess(Devices devices,
            VirtualIO virtualIO,
            RecipeList recipeList,
            MachineStatus machineStatus,
            CVisionAlignResults visionAlignResults,
            TrayData trayData)
        {
            _devices = devices;
            _virtualIO = virtualIO;
            _recipeList = recipeList;
            _visionAlignResults = visionAlignResults;
            _trayData = trayData;
        }
        #endregion

        #region Override Methods
        public override bool ProcessOrigin()
        {
            switch ((ETransferProcessOriginStep)Step.OriginStep)
            {
                case ETransferProcessOriginStep.Start:
                    FlagTransferRequestPickCell = false;
                    FlagTransferRequestPlaceCell = false;
                    FlagTransferPickDone = false;
                    FlagTransferPlaceDone = false;
                    Log.Debug("Origin Start");
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.XAxis_Origin:
                    Log.Debug("X Axis Origin");
                    XAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => XAxis.Status.IsHomeDone);
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.XAxis_Origin_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_OriginTimeout);
                        return false;
                    }
                    Log.Debug("X Axis Origin Done");
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.YAxis_Origin:
                    Log.Debug("Y Axis Origin");
                    YAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => YAxis.Status.IsHomeDone);
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.YAxis_Origin_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_OriginTimeout);
                        return false;
                    }
                    Log.Debug("Y Axis Origin Done");
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.ZAxis_Origin:
                    Log.Debug("Z Axis Origin");
                    ZAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => ZAxis.Status.IsHomeDone);
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.ZAxis_Origin_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_OriginTimeout);
                        return false;
                    }
                    Log.Debug("Z Axis Origin Done");
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.End:
                    Log.Debug("Origin End");
                    ProcessStatus = EProcessStatus.OriginDone;
                    Step.OriginStep++;
                    break;
                default:
                    Wait(20);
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
                case ESequence.AutoRun:
                    Sequence_AutoRun();
                    break;
                case ESequence.Ready:
                    Sequence_Ready();
                    break;
                case ESequence.Pick:
                    Sequence_Pick();
                    break;
                case ESequence.Inspect:
                    switch (Step.RunStep)
                    {
                        case 0:
                            if ((!_recipeList.CommonRecipe.SkipCylinder1 && !FlagVisionInspect1Done) || (!_recipeList.CommonRecipe.SkipCylinder2 && !FlagVisionInspect2Done))
                            {
                                Wait(50);
                                break;
                            }
                            FlagRequestVisionInspect1 = false;
                            FlagRequestVisionInspect2 = false;
                            Log.Debug("Vision completed");
                            Step.RunStep++;
                            break;
                        case 1:
                            if (FlagVisionInspect1Done || FlagVisionInspect2Done)
                            {
                                Wait(50);
                                break;
                            }
                            Log.Debug("Start Place");
                            Sequence = ESequence.Place;
                            Step.RunStep = (int)ETransferProcessPlaceStep.Start;
                            break;
                    }
                    break;
                case ESequence.Place:
                    Sequence_Place();
                    break;
            }
            return true;
        }
        #endregion

        #region Sequences
        private void Sequence_AutoRun()
        {
            switch ((ETransferProcessAutoRunStep)Step.RunStep)
            {
                case ETransferProcessAutoRunStep.Start:
                    Log.Debug("AutoRun Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitInputTray:
                    Log.Debug("AutoRun Wait Input Tray");
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.MaterialInputTimeout * 1000),
                        () => _devices.Inputs.InputTrayDetect.Value);
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitInputTray_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferInputTrayTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitOutputTray:
                    Log.Debug("AutoRun Wait Output Tray");
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.MaterialInputTimeout * 1000),
                        () => _devices.Inputs.OutputTrayDetect.Value);
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitOutputTray_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferOutputTrayTimeout); return; }
                    if (!_devices.Inputs.InputTrayDetect.Value)
                    {
                        Step.RunStep = (int)ETransferProcessAutoRunStep.WaitInputTray;
                        break;
                    }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.End:
                    Sequence = _resumePlace ? ESequence.Place : ESequence.Pick;
                    Log.Debug($"AutoRun: {Sequence}");
                    break;
            }
        }

        private void Sequence_Ready()
        {
            switch ((ETransferProcessReadyStep)Step.RunStep)
            {
                case ETransferProcessReadyStep.Start:
                    FlagTransferRequestPickCell = false;
                    FlagTransferRequestPlaceCell = false;
                    FlagTransferPickDone = false;
                    FlagTransferPlaceDone = false;
                    Log.Debug("Ready Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.CheckOriginDone:
                    Log.Debug("Ready Check Origin Done");
                    if (!XAxis.Status.IsHomeDone || !YAxis.Status.IsHomeDone || !ZAxis.Status.IsHomeDone)
                    {
                        RaiseAlarm(EAlarm.TransferNotOrigin);
                        return;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder1_Up:
                    Log.Debug("Ready Cylinder 1 Up");
                    Cylinder1.Forward();
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsForward);
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder1_Up_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferCylinder1_ReadyTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder2_Up:
                    Log.Debug("Ready Cylinder 2 Up");
                    Cylinder2.Forward();
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsForward);
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder2_Up_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferCylinder2_ReadyTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.XAxis_MoveReadyPosition:
                    Log.Debug("Ready X Axis Move Ready Position");
                    if (!XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisReadyPosition))
                    { RaiseAlarm(EAlarm.TransferXAxis_PickTimeout); return; }
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisReadyPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.XAxis_MoveReadyPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferXAxis_ReadyTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.YAxis_MoveReadyPosition:
                    Log.Debug("Ready Y Axis Move Ready Position");
                    if (!YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisReadyPosition))
                    { RaiseAlarm(EAlarm.TransferYAxis_ReadyTimeout); return; }
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisReadyPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.YAxis_MoveReadyPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferYAxis_ReadyTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.ZAxis_MoveReadyPosition:
                    Log.Debug("Ready Z Axis Move Ready Position");
                    if (!ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisReadyPosition))
                    { RaiseAlarm(EAlarm.TransferZAxis_ReadyTimeout); return; }
#if SIMULATION
                    Wait(200);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisReadyPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.ZAxis_MoveReadyPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { RaiseAlarm(EAlarm.TransferZAxis_ReadyTimeout); return; }
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.End:
                    Log.Debug("Ready End");
                    Sequence = ESequence.Stop;
                    break;
            }
        }

        private void Sequence_Pick()
        {
            switch ((ETransferProcessPickStep)Step.RunStep)
            {
                case ETransferProcessPickStep.Start:
                    if (!(_pickHead1Done || _recipeList.CommonRecipe.SkipCylinder1)|| !(_pickHead2Done || _recipeList.CommonRecipe.SkipCylinder2))
                    {
                        if (!_trayData.InputTray.Cells.Any(cell => cell.Status == ETrayStatus.Ready || cell.Status == ETrayStatus.Working))
                        {
                            RaiseAlarm(EAlarm.TrayInputEmpty);
                            return;
                        }
                    }
                    Log.Debug("Pick Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MovePickPosition:
                    Log.Debug("X Axis Move to Pick Position");
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisPickPosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisPickPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MovePickPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_PickTimeout);
                        return;
                    }
#endif
                    Log.Debug("X Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MovePickPosition:
                    Log.Debug("Y Axis Move to Pick Position");
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisPickPosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisPickPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MovePickPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_PickTimeout);
                        return;
                    }
#endif
                    Log.Debug("Y Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickPosition:
                    Log.Debug("Z Axis Move to Pick Position");
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisPickPosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisPickPosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickPosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PickTimeout);
                        return;
                    }
#endif
                    Log.Debug("Z Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Request:
                    if (_recipeList.CommonRecipe.SkipCylinder1 || _pickHead1Done)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.ZAxis_MovePickHead2Position;
                        break;
                    }
                    FlagTransferRequestPickCell = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPickCellReady);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Request_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPickTimeout);
                        return;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Down:
                    Cylinder1.Backward();
                    Log.Debug("Cylinder1 Down");
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Down_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick1Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder1 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum1_On:
                    _devices.Outputs.Vacuum1Blow.Value = false;
                    _devices.Outputs.Vacuum1On.Value = true;
                    Log.Debug("Vacuum1 On");
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum1_On_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum1_OnTimeout);
                        return;
                    }
#endif
                    Log.Debug("Vacuum1 On Done");
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Up:
                    Cylinder1.Forward();
#if !SIMULATION
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000),
                        () => Cylinder1.IsForward);
#endif
                    Log.Debug("Cylinder1 Up");
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Up_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick1Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder1 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Done:
                    FlagTransferPickDone = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPickDone);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Done_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPickTimeout);
                        return;
                    }
                    if (FlagTransferRequestPickCell)
                    {
                        _pickHead1Done = true;
                        FlagTransferRequestPickCell = false;
                        Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                            () => !FlagTrayPickCellReady && !FlagTrayPickDone);
                        break;
                    }
                    FlagTransferPickDone = false;
                    Log.Debug("Tray Pick Head 1 handshake completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickHead2Position:
                {
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.XAxis_MoveInspectVision1;
                        break;
                    }
                    double targetZ = _recipeList.TransferRecipe.ZAxisPickPosition + _recipeList.TransferRecipe.Picker2OffsetPick;
                    ZAxis.MoveAbs(targetZ);
#if !SIMULATION
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(targetZ));
#endif
                    Log.Debug($"Z Axis Move Pick Head 2 Position");
                    Step.RunStep++;
                    break;
                }
                case ETransferProcessPickStep.ZAxis_MovePickHead2Position_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PickTimeout);
                        return;
                    }
#endif
                    Log.Debug("Z Axis Move Pick Head 2 Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Request:
                    if (_pickHead2Done || _recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.XAxis_MoveInspectVision1;
                        break;
                    }
                    FlagTransferRequestPickCell = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPickCellReady);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Request_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPickTimeout);
                        return;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Down:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder2.Backward();
                    Wait(100);
                    Log.Debug("Cylinder2 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Down_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred) 
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick2Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder2 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum2_On:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Log.Debug("Vaccum 2 On");
                    _devices.Outputs.Vacuum2On.Value = false;
                    _devices.Outputs.Vacuum2On.Value = true;
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum2_On_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    { 
                        RaiseAlarm((int)EAlarm.Vacuum2_OnTimeout);
                        return;
                    }
#endif
                    Log.Debug("Vaccum 2 On Done");
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Up:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder2.Forward();
                    Wait(100);
                    Log.Debug("Cylinder2 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Up_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick2Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder2 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Done:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.XAxis_MoveInspectVision1;
                        break;
                    }
                    FlagTransferPickDone = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPickDone);
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Done_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPickTimeout);
                        return;
                    }
                    if (FlagTransferRequestPickCell)
                    {
                        _pickHead2Done = true;
                        FlagTransferRequestPickCell = false;
                        Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                            () => !FlagTrayPickCellReady && !FlagTrayPickDone);
                        break;
                    }
                    FlagTransferPickDone = false;
                    Log.Debug("Tray Pick Head 2 handshake completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MoveInspectVision1:
                    if(_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.XAxis_MoveInspectVision2;
                        break;
                    }    
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisInspectPosition1);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisInspectPosition1));
                    Log.Debug("X Axis Move To Inspect Vision 1");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MoveInspectVision1_Wait:
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.XAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("X Axis Move Inspect Position 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision1:
                    Log.Debug("Y Axis Move To Inspect Vision");
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisInspectionPosition1);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisInspectionPosition1));
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision1_Wait:
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.YAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("Y Axis Move Inspect Position 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision1:
                    Log.Debug("Z Axis Move Inspect Position 1");
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisInspectionPosition1);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisInspectionPosition1));
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision1_Wait:
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.ZAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("Z Axis Move Inspect Position 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MoveInspectVision2:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.IfSkipVision;
                        break;
                    }
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisInspectPosition2);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisInspectPosition2));
                    Log.Debug("X Axis Move To Inspect Vision 2");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MoveInspectVision2_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.XAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("X Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision2:
                    Log.Debug("Y Axis Move To Inspect Vision 2");
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisInspectionPosition2);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisInspectionPosition2));
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision2_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.YAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("Y Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision2:
                    Log.Debug("Z Axis Move Inspect Position");
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisInspectionPosition2);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisInspectionPosition2));
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision2_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.ZAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
#endif
                    Log.Debug("Z Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.IfSkipVision:
                    if (!_recipeList.CommonRecipe.SkipVisionCheck && (!_recipeList.CommonRecipe.SkipCylinder1|| !_recipeList.CommonRecipe.SkipCylinder2))
                    {
                        FlagRequestVisionInspect1 = !_recipeList.CommonRecipe.SkipCylinder1;
                        FlagRequestVisionInspect2 = !_recipeList.CommonRecipe.SkipCylinder2;
                        Log.Debug("Vision Check");
                        Sequence = ESequence.Inspect;
                        Step.RunStep = 0;
                        break;
                    }
                    Log.Debug("Skip Vision");
                    Step.RunStep = (int)ETransferProcessPickStep.End;
                    break;
                case ETransferProcessPickStep.End:
                    Log.Debug("Pick End");
                    Sequence = ESequence.Place;
                    break;
            }
        }

        private void Sequence_Place()
        {
            switch ((ETransferProcessPlaceStep)Step.RunStep)
            {
                case ETransferProcessPlaceStep.Start:
                    _resumePlace = true;
                    if (!(_placeHead1Done || _recipeList.CommonRecipe.SkipCylinder1)|| !(_placeHead2Done || _recipeList.CommonRecipe.SkipCylinder2))
                    {
                        if (!_trayData.OutputTray.Cells.Any(cell => cell.Status == ETrayStatus.Ready || cell.Status == ETrayStatus.Working))
                        {
                            RaiseAlarm(EAlarm.TrayOutputFull);
                            return;
                        }
                    }
                    _placeX = _recipeList.TransferRecipe.XAxisPlacePosition;
                    _placeY = _recipeList.TransferRecipe.YAxisPlacePosition;

                    if (!_recipeList.CommonRecipe.SkipVisionCheck)
                    {
                        visionResult = null;

                        if (CurrentCylinder == ECylinder.PickHead1)
                        {
                            visionResult = _visionAlignResults.VisionAlignResult1;
                        }
                        else if (CurrentCylinder == ECylinder.PickHead2)
                        {
                            visionResult = _visionAlignResults.VisionAlignResult2;
                        }
                        if (CurrentCylinder == ECylinder.PickHead1 && visionResult.Judge == EVisionJudge.OK)
                        {
                            Step.RunStep++;
                            break;
                        }
                        else if (CurrentCylinder == ECylinder.PickHead2 && visionResult.Judge == EVisionJudge.OK)
                        {
                            Step.RunStep++;
                            break;
                        }
                        else if ((CurrentCylinder == ECylinder.PickHead1 && visionResult.Judge == EVisionJudge.NG)|| (CurrentCylinder == ECylinder.PickHead2 && visionResult.Judge == EVisionJudge.NG))
                        {
                            _placeX += visionResult.X;
                            _placeY += visionResult.Y;
                            XAxis.MoveAbs(_placeX);
                            YAxis.MoveAbs(_placeY);
                        }
                    }
                    Log.Debug("Place Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.XAxis_MovePlacePosition:
                    Log.Debug("X Axis Move to Place Position");
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisPlacePosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisPlacePosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.XAxis_MovePlacePosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_PlaceTimeout);
                        return;
                    }
#endif
                    Log.Debug("X Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.YAxis_MovePlacePosition:
                    Log.Debug("Y Axis Move to Place Position");
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisPlacePosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisPlacePosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.YAxis_MovePlacePosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_PlaceTimeout);
                        return;
                    }
#endif
                    Log.Debug("Y Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlacePosition:
                    Log.Debug("Z Axis Move to Place Position");
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisPlacePosition);
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisPlacePosition));
#endif
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlacePosition_Wait:
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PlaceTimeout);
                        return;
                    }
#endif
                    Log.Debug("Z Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Request:
                    if (_placeHead1Done || _recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position;
                        break;
                    }
                    FlagTransferRequestPlaceCell = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPlaceCellReady);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Request_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPlaceTimeout);
                        return;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Down:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder1.Backward();
                    Wait(100);
                    Log.Debug("Cylinder 1 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Down_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place1Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder 1 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum1_Blow:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Log.Debug("Vaccum 1 Blow On");
                    _devices.Outputs.Vacuum1On.Value = false;
                    _devices.Outputs.Vacuum1Blow.Value = true;
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum1_Blow_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum1_BlowTimeout);
                        return;
                    }
#endif
                    Log.Debug("Vaccum Blow On Done");
                    Wait(100);
                    _devices.Outputs.Vacuum1Blow.Value = false;
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Up:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder1.Forward();
                    Wait(100);
                    Log.Debug("Cylinder 1 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Up_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place1Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder 1 Up Done");
                    _devices.Outputs.Vacuum1Blow.Value = false;
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Done:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position;
                        break;
                    }
                    FlagTransferPlaceDone = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPlaceDone);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Done_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPlaceTimeout);
                        return;
                    }
                    if (FlagTransferRequestPlaceCell)
                    {
                        _placeHead1Done = true;
                        FlagTransferRequestPlaceCell = false;
                        Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                            () => !FlagTrayPlaceCellReady && !FlagTrayPlaceDone);
                        break;
                    }
                    FlagTransferPlaceDone = false;
                    Log.Debug("Tray Place Head 2 handshake completed");
                    Step.RunStep++;
                    break;

                case ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position:
                    if(_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.End;
                        break;
                    }
                    double targetz = _recipeList.TransferRecipe.ZAxisPlacePosition + _recipeList.TransferRecipe.Picker2OffsetPlace;
                    if (!ZAxis.MoveAbs(targetz))
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PlaceTimeout);
                        return;
                    }
#if SIMULATION
                    Wait(100);
#else
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(targetz));
#endif
                    Log.Debug($"Z Axis Move Place Head 2 Position: Target={targetz}, Actual={ZAxis.Status.ActualPosition}");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position_Wait:
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    {
                        Log.Error($"Z Place Head 2 timeout: Target={_recipeList.TransferRecipe.ZAxisPlacePosition + _recipeList.TransferRecipe.Picker2OffsetPlace}, Actual={ZAxis.Status.ActualPosition}, Moving={ZAxis.Status.IsMotioning}");
                        RaiseAlarm(EAlarm.TransferZAxis_PlaceTimeout);
                        return;
                    }
#endif
                    Log.Debug("Z Axis Move Place Head2 Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Request:
                    if (_placeHead2Done)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.End;
                        break;
                    }
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.Cylinders2_Down;
                        break;
                    }
                    FlagTransferRequestPlaceCell = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPlaceCellReady);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Request_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPlaceTimeout);
                        return;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Down:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder2.Backward();
                    Wait(100);
                    Log.Debug("Cylinder 2 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Down_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
 
                    if(WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place2Timeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder 2 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum2_Blow:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Log.Debug("Vaccum 2 Blow");
                    _devices.Outputs.Vacuum2On.Value = false;
                    _devices.Outputs.Vacuum2Blow.Value = true;
                    Wait(100);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum2_Blow_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if(WaitTimeOutOccurred)
                    { 
                        RaiseAlarm(EAlarm.Vacuum2_BlowTimeout);
                        return;
                    }
#endif
                    Log.Debug("Vaccum 2 Blow Done");
                    Wait(100);
                    _devices.Outputs.Vacuum2Blow.Value = false;
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Up:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
                    Cylinder2.Forward();
                    Wait(100);
                    Log.Debug("Cylinder 2 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Up_Wait:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep++;
                        break;
                    }
#if !SIMULATION
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum2_BlowTimeout);
                        return;
                    }
#endif
                    Log.Debug("Cylinder 2 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Done:
                    if (_recipeList.CommonRecipe.SkipCylinder2)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.End;
                        break;
                    }
                    FlagTransferPlaceDone = true;
                    Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                        () => FlagTrayPlaceDone);
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Done_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TrayPlaceTimeout);
                        return;
                    }
                    if (FlagTransferRequestPlaceCell)
                    {
                        _placeHead2Done = true;
                        FlagTransferRequestPlaceCell = false;
                        Wait((int)(_recipeList.CommonRecipe.ProcessHandshakeTimeout * 1000),
                            () => !FlagTrayPlaceCellReady && !FlagTrayPlaceDone);
                        break;
                    }
                    FlagTransferPlaceDone = false;
                    Log.Debug("Tray Place Head 2 handshake completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.End:
                    _resumePlace = false;
                    _pickHead1Done = false;
                    _pickHead2Done = false;
                    _placeHead1Done = false;
                    _placeHead2Done = false;
                    Log.Debug("Place End");
                    Sequence = ESequence.AutoRun;
                    break;
            }
        }
#endregion
    }
}
