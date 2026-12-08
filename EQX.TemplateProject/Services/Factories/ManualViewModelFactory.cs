using EQX.Core.Motion;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.MVVM.ViewModels.Manual;
using EQX.TemplateProject.Recipe;
using System.Collections.ObjectModel;

namespace EQX.TemplateProject.Services.Factories
{
    public class ManualViewModelFactory
    {
        private readonly Devices _devices;
        private readonly RecipeSelector _recipeSelector;

        private RecipeList CurrentRecipe => _recipeSelector.CurrentRecipe;

        public ManualViewModelFactory(Devices devices,RecipeSelector recipeSelector)
        {
            _devices = devices;
            _recipeSelector = recipeSelector;
            _manualVMs = new Dictionary<string, ManualUnitViewModel>();
        }

        ~ManualViewModelFactory()
        {
            _manualVMs.Clear();
        }

        public ManualUnitViewModel Create(string name)
        {
            if (_manualVMs.ContainsKey(name) == false)
            {
                _manualVMs[name] = CreateVM(name);
            }

            return _manualVMs[name];
        }

        private ManualUnitViewModel CreateVM(string name)
        {
            return name switch
            {
                "Transfer" => new ManualUnitViewModel(name)
                {
                    Cylinders = new()
                    {
                        _devices.Cylinders.TransferCylinder1,
                        _devices.Cylinders.TransferCylinder2,
                    },
                    Inputs = new()
                    {
                        _devices.Inputs.Cylinder1Up, _devices.Inputs.Cylinder1Down,
                        _devices.Inputs.Vacuum1On, _devices.Inputs.Vacuum1Blow,
                        _devices.Inputs.Cylinder2Up, _devices.Inputs.Cylinder2Down,
                        _devices.Inputs.Vacuum2On, _devices.Inputs.Vacuum2Blow,
                    },
                    Outputs = new()
                    {
                        _devices.Outputs.Cylinder1Up, _devices.Outputs.Cylinder1Down,
                        _devices.Outputs.Vacuum1On, _devices.Outputs.Vacuum1Blow,
                        _devices.Outputs.Cylinder2Up, _devices.Outputs.Cylinder2Down,
                        _devices.Outputs.Vacuum2On, _devices.Outputs.Vacuum2Blow,
                    },
                    Motions = new ObservableCollection<IMotion>
                    {
                        _devices.Motions.TransferXAxis,
                        _devices.Motions.TransferYAxis,
                        _devices.Motions.TransferZAxis,
                    },
                    SemiAutoSequences = new()
                    {
                        ESemiSequence.Pick,
                        ESemiSequence.Inspect,
                        ESemiSequence.Place,
                    },
                    Recipe = CurrentRecipe.TransferRecipe,
                },
                "Tray" => new ManualUnitViewModel(name)
                {
                    Cylinders = new()
                    {
                        _devices.Cylinders.InCV_StopperCyl,
                        _devices.Cylinders.OutCV_StopperCyl,
                    },
                    Inputs = new()
                    {
                        _devices.Inputs.InCV_StopperUp, _devices.Inputs.InCV_StopperDown,
                        _devices.Inputs.OutCV_StopperUp, _devices.Inputs.OutCV_StopperDown,
                        _devices.Inputs.InputTrayDetect, _devices.Inputs.OutputTrayDetect,
                    },
                    Outputs = new()
                    {
                        _devices.Outputs.InCst_StopperUp, _devices.Outputs.InCst_StopperDown,
                        _devices.Outputs.OutCst_StopperUp, _devices.Outputs.OutCst_StopperDown,
                    },
                    SemiAutoSequences = new()
                    {
                        ESemiSequence.CheckTray,
                    },
                    Recipe = CurrentRecipe.TrayRecipe,
                },
                "Vision" => new ManualUnitViewModel(name)
                {
                    Inputs = new()
                    {
                        _devices.Inputs.Vacuum1On,
                        _devices.Inputs.Vacuum2On,
                    },
                    Outputs = new()
                    {
                        _devices.Outputs.Vacuum1On, _devices.Outputs.Vacuum1Blow,
                        _devices.Outputs.Vacuum2On, _devices.Outputs.Vacuum2Blow,
                    },
                    Motions = new ObservableCollection<IMotion>
                    {
                        _devices.Motions.TransferXAxis,
                        _devices.Motions.TransferYAxis,
                        _devices.Motions.TransferZAxis,
                    },
                    SemiAutoSequences = new()
                    {
                        ESemiSequence.Inspect,
                    },
                    Recipe = CurrentRecipe.VisionRecipe,
                },
                _ => throw new ArgumentException($"Unknown manual unit: {name}")
            };
        }

        #region Private Fields
        private Dictionary<string, ManualUnitViewModel> _manualVMs;
        #endregion
    }
}
