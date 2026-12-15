using EQX.Core.InOut;
using EQX.Core.Sequence;
using EQX.Core.Units;
using EQX.InOut.Virtual;
using EQX.Process;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Defines.Devices.Tray;
using EQX.TemplateProject.Defines.Process.Step.TrayProcess;
using EQX.TemplateProject.MVVM.Models;
using EQX.TemplateProject.Recipe;

namespace EQX.TemplateProject.Process
{
    public class TrayProcess : ProcessBase<ESequence>
    {
        #region Privates
        private readonly Devices _devices;
        private readonly VirtualIO _virtualIO;
        private readonly RecipeList _recipeList;
        private readonly TrayData _trayData;
        private ITrayCell<ETrayStatus>? _trayStatus;
        #endregion

        #region IO
        private bool InputTrayDetect => _devices.Inputs.InputTrayDetect.Value;
        private bool OutputTrayDetect => _devices.Inputs.OutputTrayDetect.Value;
        #endregion

        #region Flags
        private IDInputDevice VirtualInput => _virtualIO.TrayProcessInput;
        private IDOutputDevice VirtualOutput => _virtualIO.TrayProcessOutput;
        private bool FlagTrayPickCellReady
        {
            set { VirtualOutput[(int)ETrayProcessOutput.TRAY_PICK_CELL_READY] = value; }
        }
        private bool FlagTrayPlaceCellReady
        {
            set { VirtualOutput[(int)ETrayProcessOutput.TRAY_PLACE_CELL_READY] = value; }
        }
        private bool FlagTransferRequestPickCell
        {
            get { return VirtualInput[(int)ETrayProcessInput.TRANSFER_REQUEST_PICK_CELL]; }
        }
        private bool FlagTransferRequestPlaceCell
        {
            get { return VirtualInput[(int)ETrayProcessInput.TRANSFER_REQUEST_PLACE_CELL]; }
        }
        private bool FlagTransferPickDone
        {
            get { return VirtualInput[(int)ETrayProcessInput.TRANSFER_PICK_DONE]; }
        }
        private bool FlagTransferPlaceDone
        {
            get { return VirtualInput[(int)ETrayProcessInput.TRANSFER_PLACE_DONE]; }
        }
        #endregion
        #region Constructor
        public TrayProcess(Devices devices, VirtualIO virtualIO, RecipeList recipeList, TrayData trayData)
        {
            _devices = devices;
            _virtualIO = virtualIO;
            _recipeList = recipeList;
            _trayData = trayData;
        }
        #endregion

        #region Override Methods
        public override bool ProcessOrigin()
        {
            switch ((ETrayProcessOriginStep)Step.OriginStep)
            {
                case ETrayProcessOriginStep.Start:
                    Log.Debug("Tray Origin Start");
                    Step.OriginStep++;
                    break;
                case ETrayProcessOriginStep.ClearFlags:
                    Log.Debug("Clear Flags");
                    _trayStatus = null;
                    ClearFlags();
                    Step.OriginStep++;
                    break;
                case ETrayProcessOriginStep.End:
                    Log.Debug("Tray Origin Done");
                    ProcessStatus = EProcessStatus.OriginDone;
                    Step.OriginStep++;
                    break;
            }
            return true;
        }

        public override bool ProcessToRun()
        {
            switch ((ETrayProcessToRunStep)Step.ToRunStep)
            {
                case ETrayProcessToRunStep.Start:
                    Log.Debug("To Run Start");
                    Step.RunStep = 0;
                    Step.ToRunStep++;
                    break;
                case ETrayProcessToRunStep.Clear_Flags:
                    Log.Debug("Clear Flags");
                    _trayStatus = null;
                    ClearFlags();
                    Step.ToRunStep++;
                    break;
                case ETrayProcessToRunStep.End:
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
                case ESequence.CheckTray:
                    Sequence_CheckTray();
                    break;
                case ESequence.PreparePickCell:
                    Sequence_PreparePickCell();
                    break;
                case ESequence.PreparePlaceCell:
                    Sequence_PreparePlaceCell();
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
            if (_virtualIO?.TrayProcessOutput is MappableOutputDevice<ETrayProcessOutput> output)
            {
                output.ClearOutputs();
            }
        }
        #endregion
        #region Sequences
        private void Sequence_Ready()
        {
            switch ((ETrayProcessReadyStep)Step.RunStep)
            {
                case ETrayProcessReadyStep.Start:
                    Log.Debug("Ready Start");
                    Step.RunStep++;
                    break;
                case ETrayProcessReadyStep.ClearFlags:
                    _trayStatus = null;
                    ClearFlags();
                    Log.Debug("Clear Flag");
                    Step.RunStep++;
                    break;
                case ETrayProcessReadyStep.CheckTrayRecipe:
                    Log.Debug("Check Tray Recipe");
                    Step.RunStep++;
                    break;
                case ETrayProcessReadyStep.CheckTransferReady:
                    Log.Debug("Check Transfer Ready");
                    Step.RunStep++;
                    break;
                case ETrayProcessReadyStep.End:
                    Log.Debug("Tray Ready Done");
                    Sequence = ESequence.Stop;
                    break;
            }
        }
        private void Sequence_AutoRun()
        {
            switch ((ETrayProcessAutoRunStep)Step.RunStep)
            {
                case ETrayProcessAutoRunStep.Start:
                    Log.Debug("Tray AutoRun Start");
                    Step.RunStep++;
                    break;
                case ETrayProcessAutoRunStep.CheckTrayStatus:
                    Sequence = ESequence.CheckTray;
                    break;
                case ETrayProcessAutoRunStep.WaitTransferRequest:
                    if (FlagTransferRequestPickCell) Sequence = ESequence.PreparePickCell;
                    else if (FlagTransferRequestPlaceCell) Sequence = ESequence.PreparePlaceCell;
                    break;
                case ETrayProcessAutoRunStep.End:
                    Sequence = ESequence.Stop;
                    break;
            }
        }
        private void Sequence_CheckTray()
        {
            switch ((ETrayProcessCheckTrayStep)Step.RunStep)
            {
                case ETrayProcessCheckTrayStep.Start:
                    Log.Debug("Check Tray Start");
                    Step.RunStep++;
                    break;
                case ETrayProcessCheckTrayStep.InputTrayCheck:
                    Wait((int)(_recipeList.CommonRecipe.MaterialInputTimeout * 1000),
                        () => InputTrayDetect);
                    Log.Debug("Check Input Tray");
                    Step.RunStep++;
                    break;
                case ETrayProcessCheckTrayStep.InputTrayCheck_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferInputTrayTimeout);
                        return;
                    }
                    Log.Debug("Check Tray Input Done");
                    Step.RunStep++;
                    break;
                case ETrayProcessCheckTrayStep.OutputTrayCheck:
                    Wait((int)(_recipeList.CommonRecipe.MaterialInputTimeout * 1000),
                        () => OutputTrayDetect);
                    Log.Debug("Check Output Tray");
                    Step.RunStep++;
                    break;
                case ETrayProcessCheckTrayStep.OutputTrayCheck_Wait:
                    if (WaitTimeOutOccurred)
                    {
                        RaiseAlarm(EAlarm.TransferOutputTrayTimeout);
                        return;
                    }
                    Log.Debug("Check Output Tray Done");
                    Step.RunStep++;
                    break;
                case ETrayProcessCheckTrayStep.End:
                    Sequence = ESequence.AutoRun;
                    Log.Debug("Check Tray Done");
                    Step.RunStep = (int)ETrayProcessAutoRunStep.WaitTransferRequest;
                    break;
            }
        }
        private void Sequence_PreparePickCell()
        {
            switch((ETrayProcessPreparePickCellStep)Step.RunStep)
            {
                case ETrayProcessPreparePickCellStep.Start:
                    _trayStatus = _trayData.InputTray.Cells.FirstOrDefault(cell => cell.Status == ETrayStatus.Ready);
                    if (_trayStatus == null)
                    {
                        RaiseAlarm(EAlarm.TrayInputEmpty);
                        break;
                    }
                    _trayStatus.Status = ETrayStatus.Working;
                    FlagTrayPickCellReady = true;
                    Log.Debug("Input Tray cell Working");
                    Step.RunStep++;
                    break;
                case ETrayProcessPreparePickCellStep.WaitTransferDone:
                    if (!FlagTransferPickDone)
                    {
                        Wait(20);
                        break;
                    }
                    _trayStatus.Status = ETrayStatus.Pass;
                    FlagTrayPickCellReady = false;
                    Log.Debug("Transfer Pick Done");
                    Step.RunStep++;
                    break;
                case ETrayProcessPreparePickCellStep.End:
                    if (FlagTransferPickDone)
                    {
                        Wait(20);
                        break;
                    }
                    Log.Debug("Pick Cell Done");
                    Sequence = ESequence.AutoRun;
                    Step.RunStep = (int)ETrayProcessAutoRunStep.WaitTransferRequest;
                    break;
            }
        }
        private void Sequence_PreparePlaceCell()
        {
            switch ((ETrayProcessPreparePlaceCellStep)Step.RunStep)
            {
                case ETrayProcessPreparePlaceCellStep.Start:
                    _trayStatus = _trayData.OutputTray.Cells.FirstOrDefault(cell => cell.Status == ETrayStatus.Ready);
                    if (_trayStatus == null) 
                    { 
                        RaiseAlarm(EAlarm.TrayOutputFull);
                        break; 
                    }
                    _trayStatus.Status = ETrayStatus.Working;
                    FlagTrayPlaceCellReady = true;
                    Step.RunStep++;
                    break;
                case ETrayProcessPreparePlaceCellStep.WaitTransferDone:
                    if (!FlagTransferPlaceDone)
                    {
                        Wait(20);
                        break;
                    }
                    _trayStatus.Status = ETrayStatus.Pass;
                    FlagTrayPlaceCellReady = false;
                    Log.Debug("Transfer Place Done");
                    Step.RunStep++;
                    break;
                case ETrayProcessPreparePlaceCellStep.End:
                    if (FlagTransferPlaceDone)
                    {
                        Wait(20);
                        break;
                    }
                    Log.Debug("Place Cell Done");
                    Sequence = ESequence.AutoRun;
                    Step.RunStep = (int)ETrayProcessAutoRunStep.WaitTransferRequest;
                    break;
            }
        }
        #endregion
    }
}
