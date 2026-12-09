using CommunityToolkit.Mvvm.Input;
using EQX.Core.Common;
using log4net;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.Process;
using EQX.TemplateProject.Recipe;

namespace EQX.TemplateProject.MVVM.ViewModels
{
    public class DevViewModel : ViewModelBase
    {
        public Devices Devices { get; }
        public MachineStatus MachineStatus { get; }
        public CommonRecipe Recipe { get; }
        public IRelayCommand TransferCylindersUpCommand { get; }
        public IRelayCommand TransferCylindersDownCommand { get; }
        public IRelayCommand<Type> NavigateCommand { get; }

        public DevViewModel(
            Devices devices,
            MachineStatus machineStatus,
            RecipeList recipes,
            INavigationService navigationService)
        {
            Name = "Dev";
            Devices = devices;
            MachineStatus = machineStatus;
            Recipe = recipes.CommonRecipe;
            Log = LogManager.GetLogger("DevVM");
            TransferCylindersUpCommand = new RelayCommand(() =>
            {
                if (!MachineStatus.IsStandByProcessMode) return;
                Devices.Cylinders.TransferCylinder1.Forward();
                Devices.Cylinders.TransferCylinder2.Forward();
                Log.Info("Transfer cylinders up requested.");
            });
            TransferCylindersDownCommand = new RelayCommand(() =>
            {
                if (!MachineStatus.IsStandByProcessMode) return;
                Devices.Cylinders.TransferCylinder1.Backward();
                Devices.Cylinders.TransferCylinder2.Backward();
                Log.Info("Transfer cylinders down requested.");
            });
            NavigateCommand = new RelayCommand<Type>(viewModelType =>
            {
                if (viewModelType != null) navigationService.NavigateTo(viewModelType);
            });
        }
    }
}
