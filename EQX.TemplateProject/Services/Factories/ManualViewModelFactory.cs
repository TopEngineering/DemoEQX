using EQX.Core.Motion;
using EQX.TemplateProject.Defines;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.MVVM.ViewModels.Manual;
using EQX.TemplateProject.Recipe;
using System.Collections.ObjectModel;
using System.Windows;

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
            if (name == "Semi Sequence")
                return new ManualUnitViewModel(name)
                {
                    SemiAutoSequences = new() { ESemiSequence.Pick, ESemiSequence.Inspect, ESemiSequence.Place }
                };

            if (name is "Cylinder 1" or "Cylinder 2")
                return new ManualUnitViewModel(name)
                {
                    Cylinders = new() { name == "Cylinder 1" ? _devices.Cylinders.TransferCylinder1 : _devices.Cylinders.TransferCylinder2 },
                    Inputs = name == "Cylinder 1"
                        ? new() { _devices.Inputs.Cylinder1Up, _devices.Inputs.Cylinder1Down }
                        : new() { _devices.Inputs.Cylinder2Up, _devices.Inputs.Cylinder2Down }
                };

            IMotion axis = name switch
            {
                "X Axis" => _devices.Motions.TransferXAxis,
                "Y Axis" => _devices.Motions.TransferYAxis,
                "Z Axis" => _devices.Motions.TransferZAxis,
                _ => throw new ArgumentException($"Unknown manual unit: {name}")
            };
            return new ManualUnitViewModel(name)
            {
                Motions = new ObservableCollection<IMotion> { axis },
                SelectedAxis = axis,
                Speed = axis.Parameter.Velocity > 0 ? axis.Parameter.Velocity : 1
            };
        }

        #region Private Fields
        private Dictionary<string, ManualUnitViewModel> _manualVMs;
        #endregion
    }
}
