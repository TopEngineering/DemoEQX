using EQX.Core.InOut;
using EQX.Core.Motion;
using EQX.Core.Sequence;
using EQX.Core.Vision;
using EQX.InOut.Virtual;
using EQX.Process;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Cylinder;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Defines.Devices.Tray;
using EQX.TemplateProject.Defines.Process.Step.TransferProcess;
using EQX.TemplateProject.Defines.Vision;
using EQX.TemplateProject.MVVM.Models;
using EQX.TemplateProject.Recipe;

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

        #region IO
        private bool In_InputTrayDetect => _devices.Inputs.InputTrayDetect.Value;
        private bool In_OutputTrayDetect => _devices.Inputs.OutputTrayDetect.Value;
        private bool In_Vacuum1On => _devices.Inputs.Vacuum1On.Value;
        private bool In_Vacuum1Blow => _devices.Inputs.Vacuum1Blow.Value;
        private bool In_Vacuum2On => _devices.Inputs.Vacuum2On.Value;
        private bool In_Vacuum2Blow => _devices.Inputs.Vacuum2Blow.Value;

        private bool IsVacuum1On => In_Vacuum1On && !In_Vacuum1Blow;
        private bool IsVacuum1Blow => In_Vacuum1Blow && !In_Vacuum1On;
        private bool IsVacuum2On => In_Vacuum2On && !In_Vacuum2Blow;
        private bool IsVacuum2Blow => In_Vacuum2Blow && !In_Vacuum2On;

        private IDOutput Out_Vacuum1On => _devices.Outputs.Vacuum1On;
        private IDOutput Out_Vacuum1Blow => _devices.Outputs.Vacuum1Blow;
        private IDOutput Out_Vacuum2On => _devices.Outputs.Vacuum2On;
        private IDOutput Out_Vacuum2Blow => _devices.Outputs.Vacuum2Blow;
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
        private bool FlagVisionInspectDone => _recipeList.CommonRecipe.SkipCylinder2 ? FlagVisionInspect1Done : FlagVisionInspect2Done;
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
                    ClearFlags();
                    Log.Debug("Origin Start");
                    Step.OriginStep++;
                    break;
                case ETransferProcessOriginStep.XAxis_Origin:
                    XAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => XAxis.Status.IsHomeDone);
                    Log.Debug("X Axis Origin");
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
                    YAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => YAxis.Status.IsHomeDone);
                    Log.Debug("Y Axis Origin");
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
                    ZAxis.SearchOrigin();
                    Wait((int)(_recipeList.CommonRecipe.MotionOriginTimeout * 1000), () => ZAxis.Status.IsHomeDone);
                    Log.Debug("Z Axis Origin");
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
                    ProcessStatus = EProcessStatus.OriginDone;
                    Log.Debug("Origin End");
                    Step.OriginStep++;
                    break;
                default:
                    Wait(20);
                    break;
            }
            return true;
        }

        public override bool ProcessToRun()
        {
            switch ((ETransferProcessToRunStep)Step.ToRunStep)
            {
                case ETransferProcessToRunStep.Start:
                    Log.Debug("To Run Start");
                    Step.ToRunStep++;
                    break;
                case ETransferProcessToRunStep.Clear_Flags:
                    ClearFlags();
                    Log.Debug("Clear Flags");
                    Step.ToRunStep++;
                    break;
                case ETransferProcessToRunStep.End:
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
                case ESequence.AutoRun:
                    Sequence_AutoRun();
                    break;
                case ESequence.Ready:
                    Sequence_Ready();
                    break;
                case ESequence.Pick:
                    Sequence_Pick();
                    break;
                case ESequence.Place:
                    Sequence_Place();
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
            if (_virtualIO?.TransferProcessOutput is MappableOutputDevice<ETransferProcessOutput> output)
            {
                output.ClearOutputs();
            }
        }

        private void ClearPickPlaceFlags()
        {
            _resumePlace = false;
            _pickHead1Done = false;
            _pickHead2Done = false;
            _placeHead1Done = false;
            _placeHead2Done = false;
        }

        private void Cylinder1UpDown(bool UpDown)
        {
            if (UpDown == true) 
            {
                Cylinder1.Forward();
            }
            else
            {
                Cylinder1.Backward();
            }
        }

        private void Cylinder2UpDown(bool UpDown)
        {
            if (UpDown == true)
            {
                Cylinder2.Forward();
            }
            else
            {
                Cylinder2.Backward();
            }
        }

        private void Vacuum1OnOff(bool OnOff)
        {
            if (OnOff)
            {
                Out_Vacuum1Blow.Value = false;
                Out_Vacuum1On.Value = true;
            }
            else
            {
                Out_Vacuum1On.Value = false;
                Out_Vacuum1Blow.Value = true;
            }
        }

        private void Vacuum2OnOff(bool OnOff)
        {
            if (OnOff)
            {
                Out_Vacuum2Blow.Value = false;
                Out_Vacuum2On.Value = true;
            }
            else
            {
                Out_Vacuum2On.Value = false;
                Out_Vacuum2Blow.Value = true;
            }
        }

        private void UpdatePlacePosition(VisionAlignResult result)
        {
            _placeX = _recipeList.TransferRecipe.XAxisPlacePosition;
            _placeY = _recipeList.TransferRecipe.YAxisPlacePosition;
            if (!_recipeList.CommonRecipe.SkipVisionCheck && result.Judge == EVisionJudge.OK)
            {
                _placeX += result.X;
                _placeY += result.Y;
            }
        }
        #endregion

        #region Sequences
        private void Sequence_Ready()
        {
            switch ((ETransferProcessReadyStep)Step.RunStep)
            {
                case ETransferProcessReadyStep.Start:
                    ClearFlags();
                    Log.Debug("Ready Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.CheckOriginDone:
                    if (!XAxis.Status.IsHomeDone || !YAxis.Status.IsHomeDone || !ZAxis.Status.IsHomeDone)
                    {
                        RaiseAlarm(EAlarm.TransferNotOrigin);
                        return;
                    }
                    Log.Debug("Ready Check Origin Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder1_Up:
                    Cylinder1UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsForward);
                    Log.Debug("Cylinder 1 Up Ready");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder1_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder1_Timeout);
                        return;
                    }
                    Log.Debug("Cylinder 1 Up Ready Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder2_Up:
                    Cylinder2UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsForward);
                    Log.Debug("Cylinder 2 Up Ready Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.Cylinder2_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder2_Timeout);
                        return;
                    }
                    Log.Debug("Cylinder Up Ready Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.XAxis_MoveReadyPosition:
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisReadyPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisReadyPosition));
                    Log.Debug("Ready X Axis Move Ready Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.XAxis_MoveReadyPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_ReadyTimeout);
                        return;
                    }
                    Log.Debug("X Axis Move Ready Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.YAxis_MoveReadyPosition:
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisReadyPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisReadyPosition));
                    Log.Debug("Ready Y Axis Move Ready Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.YAxis_MoveReadyPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_ReadyTimeout);
                        return;
                    }
                    Log.Debug("Y Axis Move Ready Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.ZAxis_MoveReadyPosition:
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisReadyPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisReadyPosition));
                    Log.Debug("Ready Z Axis Move Ready Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.ZAxis_MoveReadyPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_ReadyTimeout);
                        return;
                    }
                    Log.Debug("Z Axis Move Ready Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessReadyStep.End:
                    Log.Debug("Ready End");
                    Sequence = ESequence.Stop;
                    break;
            }
        }

        private void Sequence_AutoRun()
        {
            switch ((ETransferProcessAutoRunStep)Step.RunStep)
            {
                case ETransferProcessAutoRunStep.Start:
                    Log.Debug("AutoRun Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitTray:
                    Wait((int)(_recipeList.CommonRecipe.MaterialInputTimeout * 1000),
                        () => In_InputTrayDetect && In_OutputTrayDetect);
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.WaitTray_Done:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(!In_InputTrayDetect
                            ? EAlarm.TransferInputTrayTimeout
                            : EAlarm.TransferOutputTrayTimeout);
                        break;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessAutoRunStep.End:
                    Sequence = _resumePlace ? ESequence.Place : ESequence.Pick;
                    Log.Debug($"AutoRun: {Sequence}");
                    break;
            }
        }

        private void Sequence_Pick()
        {
            switch ((ETransferProcessPickStep)Step.RunStep)
            {
                case ETransferProcessPickStep.Start:
                    Log.Debug("Pick Start");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MovePickPosition:
                    XAxis.MoveAbs(_recipeList.TransferRecipe.XAxisPickPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_recipeList.TransferRecipe.XAxisPickPosition));
                    Log.Debug("X Axis Move to Pick Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MovePickPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_PickTimeout);
                        return;
                    }
                    Log.Debug("X Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MovePickPosition:
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisPickPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisPickPosition));
                    Log.Debug("Y Axis Move to Pick Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MovePickPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_PickTimeout);
                        return;
                    }
                    Log.Debug("Y Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickPosition:
                    if (_recipeList.CommonRecipe.SkipCylinder1 || _pickHead1Done)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.ZAxis_MovePickHead2Position;
                        break;
                    }
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisPickPosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisPickPosition));
                    Log.Debug("Z Axis Move to Pick Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickPosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PickTimeout);
                        return;
                    }
                    Log.Debug("Z Axis Move Pick Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Request:
                    FlagTransferRequestPickCell = true;
                    Log.Debug("Tray Pick 1 Request");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Request_Wait:
                    if (!FlagTrayPickCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    Log.Debug("Tray Pick 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Down:
                    Cylinder1UpDown(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsBackward);
                    Log.Debug("Cylinder1 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Down_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick1Timeout);
                        return;
                    }
                    Log.Debug("Cylinder1 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum1_On:
                    Vacuum1OnOff(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => IsVacuum1On);
                    Log.Debug("Vacuum1 On");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum1_On_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum1_OnTimeout);
                        return;
                    }
                    Log.Debug("Vacuum1 On Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Up:
                    Cylinder1UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsForward);
                    Log.Debug("Cylinder1 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders1_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick1Timeout);
                        return;
                    }
                    Log.Debug("Cylinder1 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick1Done:
                    FlagTransferRequestPickCell = false;
                    FlagTransferPickDone = true;
                    if (FlagTrayPickCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    _pickHead1Done = true;
                    FlagTransferPickDone = false;
                    Log.Debug("Tray Pick Head 1 completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MovePickHead2Position:
                {
                    if (_recipeList.CommonRecipe.SkipCylinder2 || _pickHead2Done)
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.XAxis_MoveInspectVision1;
                        break;
                    }
                    double targetZ = _recipeList.TransferRecipe.ZAxisPickPosition + _recipeList.TransferRecipe.Picker2OffsetPick;
                    ZAxis.MoveAbs(targetZ);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(targetZ));
                    Log.Debug("Z Axis Move Pick Head 2 Position");
                    Step.RunStep++;
                    break;
                }
                case ETransferProcessPickStep.ZAxis_MovePickHead2Position_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PickTimeout);
                        return;
                    }
                    Log.Debug("Z Axis Move Pick Head 2 Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Request:
                    FlagTransferRequestPickCell = true;
                    Log.Debug("Tray Pick 2 Request");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Request_Wait:
                    if (!FlagTrayPickCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    Log.Debug("Tray Pick 2 Request Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Down:
                    Cylinder2UpDown(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsBackward);
                    Log.Debug("Cylinder2 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Down_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick2Timeout);
                        return;
                    }
                    Log.Debug("Cylinder2 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum2_On:
                    Vacuum2OnOff(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => IsVacuum2On);
                    Log.Debug("Vacuum 2 On");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Vacuum2_On_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm((int)EAlarm.Vacuum2_OnTimeout);
                        return;
                    }
                    Log.Debug("Vacuum 2 On Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Up:
                    Cylinder2UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsForward);
                    Log.Debug("Cylinder2 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.Cylinders2_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Pick2Timeout);
                        return;
                    }
                    Log.Debug("Cylinder2 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.TrayPick2Done:
                    FlagTransferRequestPickCell = false;
                    FlagTransferPickDone = true;
                    if (FlagTrayPickCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    _pickHead2Done = true;
                    FlagTransferPickDone = false;
                    Log.Debug("Tray Pick Head 2 completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.XAxis_MoveInspectVision1:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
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
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.XAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
                    Log.Debug("X Axis Move Inspect Position 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision1:
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisInspectionPosition1);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisInspectionPosition1));
                    Log.Debug("Y Axis Move To Inspect Vision");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision1_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.YAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
                    Log.Debug("Y Axis Move Inspect Position 1 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision1:
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisInspectionPosition1);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisInspectionPosition1));
                    Log.Debug("Z Axis Move Inspect Position 1");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision1_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.ZAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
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
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.XAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
                    Log.Debug("X Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision2:
                    YAxis.MoveAbs(_recipeList.TransferRecipe.YAxisInspectionPosition2);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_recipeList.TransferRecipe.YAxisInspectionPosition2));
                    Log.Debug("Y Axis Move To Inspect Vision 2");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.YAxis_MoveInspectVision2_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.YAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
                    Log.Debug("Y Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision2:
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisInspectionPosition2);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisInspectionPosition2));
                    Log.Debug("Z Axis Move Inspect Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.ZAxis_MoveInspectVision2_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.ZAxis_MoveInspectPosition_TimeOut);
                        break;
                    }
                    Log.Debug("Z Axis Move Inspect Position 2 Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.IfSkipVision:
                    if (_recipeList.CommonRecipe.SkipVisionCheck || (_recipeList.CommonRecipe.SkipCylinder1 && _recipeList.CommonRecipe.SkipCylinder2))
                    {
                        Step.RunStep = (int)ETransferProcessPickStep.End;
                        break;
                    }
                    FlagRequestVisionInspect1 = !_recipeList.CommonRecipe.SkipCylinder1;
                    FlagRequestVisionInspect2 = !_recipeList.CommonRecipe.SkipCylinder2;
                    Log.Debug("Vision Check");
                    Step.RunStep++;
                    break;
                case ETransferProcessPickStep.WaitVisionInspectDone:
                    if (!FlagVisionInspectDone)
                    {
                        Wait(50);
                        break;
                    }
                    FlagRequestVisionInspect1 = false;
                    FlagRequestVisionInspect2 = false;
                    Log.Debug("Vision completed");
                    Step.RunStep++;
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
                    UpdatePlacePosition(_recipeList.CommonRecipe.SkipCylinder1
                        ? _visionAlignResults.VisionAlignResult2
                        : _visionAlignResults.VisionAlignResult1);
                    Log.Debug($"Place Start (X={_placeX:F3}, Y={_placeY:F3})");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.XAxis_MovePlacePosition:
                    XAxis.MoveAbs(_placeX);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => XAxis.IsOnPosition(_placeX));
                    Log.Debug("X Axis Move to Place Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.XAxis_MovePlacePosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferXAxis_PlaceTimeout);
                        return;
                    }
                    Log.Debug("X Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.YAxis_MovePlacePosition:
                    YAxis.MoveAbs(_placeY);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => YAxis.IsOnPosition(_placeY));
                    Log.Debug("Y Axis Move to Place Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.YAxis_MovePlacePosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferYAxis_PlaceTimeout);
                        return;
                    }
                    Log.Debug("Y Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlacePosition:
                    ZAxis.MoveAbs(_recipeList.TransferRecipe.ZAxisPlacePosition);
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(_recipeList.TransferRecipe.ZAxisPlacePosition));
                    Log.Debug("Z Axis Move to Place Position");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlacePosition_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PlaceTimeout);
                        return;
                    }
                    Log.Debug("Z Axis Move Place Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Request:
                    if (_placeHead1Done)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position;
                        break;
                    }
                    FlagTransferRequestPlaceCell = true;
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Request_Wait:
                    if (!FlagTrayPlaceCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Down:
                    if (_recipeList.CommonRecipe.SkipCylinder1)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position;
                        break;
                    }
                    Cylinder1UpDown(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsBackward);
                    Log.Debug("Cylinder 1 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Down_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place1Timeout);
                        return;
                    }
                    Log.Debug("Cylinder 1 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum1_Blow:
                    Vacuum1OnOff(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => IsVacuum1Blow);
                    Log.Debug("Vacuum 1 Blow On");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum1_Blow_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum1_BlowTimeout);
                        return;
                    }
                    Log.Debug("Vacuum Blow On Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Up:
                    Cylinder1UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder1.IsForward);
                    Log.Debug("Cylinder 1 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders1_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place1Timeout);
                        return;
                    }
                    Out_Vacuum1Blow.Value = false;
                    Log.Debug("Cylinder 1 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace1Done:
                    FlagTransferRequestPlaceCell = false;
                    FlagTransferPlaceDone = true;
                    if (FlagTrayPlaceCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    _placeHead1Done = true;
                    FlagTransferPlaceDone = false;
                    Log.Debug("Tray Place Head 1 completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position:
                {
                    if (_recipeList.CommonRecipe.SkipCylinder2)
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
                    Wait((int)(_recipeList.CommonRecipe.MotionMoveTimeOut * 1000),
                        () => ZAxis.IsOnPosition(targetz));
                    Log.Debug($"Z Axis Move Place Head 2 Position: Target={targetz}, Actual={ZAxis.Status.ActualPosition}");
                    Step.RunStep++;
                    break;
                }
                case ETransferProcessPlaceStep.ZAxis_MovePlaceHead2Position_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferZAxis_PlaceTimeout);
                        return;
                    }
                    Log.Debug("Z Axis Move Place Head2 Position Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Request:
                    if (_placeHead2Done)
                    {
                        Step.RunStep = (int)ETransferProcessPlaceStep.End;
                        break;
                    }
                    FlagTransferRequestPlaceCell = true;
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Request_Wait:
                    if (!FlagTrayPlaceCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Down:
                    Cylinder2UpDown(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsBackward);
                    Log.Debug("Cylinder 2 Down");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Down_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferCylinder_Place2Timeout);
                        return;
                    }
                    Log.Debug("Cylinder 2 Down Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum2_Blow:
                    Vacuum2OnOff(false);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => IsVacuum2Blow);
                    Log.Debug("Vacuum 2 Blow");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Vacuum2_Blow_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum2_BlowTimeout);
                        return;
                    }
                    Log.Debug("Vacuum 2 Blow Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Up:
                    Cylinder2UpDown(true);
                    Wait((int)(_recipeList.CommonRecipe.CylinderMoveTimeout * 1000), () => Cylinder2.IsForward);
                    Log.Debug("Cylinder 2 Up");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.Cylinders2_Up_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.Vacuum2_BlowTimeout);
                        return;
                    }
                    Log.Debug("Cylinder 2 Up Done");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.TrayPlace2Done:
                    FlagTransferRequestPlaceCell = false;
                    FlagTransferPlaceDone = true;
                    if (FlagTrayPlaceCellReady)
                    {
                        Wait(20);
                        break;
                    }
                    _placeHead2Done = true;
                    FlagTransferPlaceDone = false;
                    Log.Debug("Tray Place Head 2 completed");
                    Step.RunStep++;
                    break;
                case ETransferProcessPlaceStep.End:
                    ClearPickPlaceFlags();
                    Log.Debug("Place End");
                    Sequence = ESequence.AutoRun;
                    break;
            }
        }
        #endregion
    }
}
