using EQX.Core.Recipe;
using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.MVVM.ViewModels.Teaching;
using EQX.TemplateProject.Recipe;
using System.Collections.ObjectModel;

namespace EQX.TemplateProject.Services.Factories
{
    public class TeachingViewModelFactory
    {
        public TeachingViewModelFactory(RecipeSelector recipeSelector, Devices devices)
        {
            _recipeSelector = recipeSelector;
            _devices = devices;

            _unitTeachingVMs = new Dictionary<string, UnitTeachingViewModel>();
        }

        ~TeachingViewModelFactory()
        {
            _unitTeachingVMs.Clear();
        }

        public UnitTeachingViewModel Create(string name)
        {
            if (_unitTeachingVMs.ContainsKey(name) == false)
            {
                _unitTeachingVMs.Add(name, CreateVM(name));
            }

            return _unitTeachingVMs[name];
        }

        #region Private Methods
        private UnitTeachingViewModel CreateVM(string name)
        {
            var groupedPositions = CreateTransferGroupedPositions();
            return new UnitTeachingViewModel(name, _recipeSelector)
            {
                Motions = new() { _devices.Motions.TransferXAxis, _devices.Motions.TransferYAxis, _devices.Motions.TransferZAxis },
                Cylinders = new() { _devices.Cylinders.TransferCylinder1, _devices.Cylinders.TransferCylinder2 },
                Inputs = new()
                {
                    _devices.Inputs.Cylinder1Up, _devices.Inputs.Cylinder1Down,
                    _devices.Inputs.Cylinder2Up, _devices.Inputs.Cylinder2Down,
                    _devices.Inputs.Vacuum1On, _devices.Inputs.Vacuum1Blow,
                    _devices.Inputs.Vacuum2On, _devices.Inputs.Vacuum2Blow
                },
                Outputs = new()
                {
                    _devices.Outputs.Vacuum1On, _devices.Outputs.Vacuum1Blow,
                    _devices.Outputs.Vacuum2On, _devices.Outputs.Vacuum2Blow
                },
                GroupedPositions = groupedPositions,
                SelectedGroupedPosition = groupedPositions.FirstOrDefault()
            };
        }
        private ObservableCollection<MultiPointPosition> CreateTransferGroupedPositions()
        {
            var manager = new RecipePositionManagerBase<RecipeList>(_recipeSelector.CurrentRecipe, _devices.Motions.All);
            var x = _devices.Motions.TransferXAxis;
            var y = _devices.Motions.TransferYAxis;
            var z = _devices.Motions.TransferZAxis;
            return new ObservableCollection<MultiPointPosition>
            {
                CreateGroup("Ready",
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.XAxisReadyPosition, x),
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.YAxisReadyPosition, y),
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.ZAxisReadyPosition, z)),
                CreateGroup("Pick",
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.XAxisPickPosition, x),
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.YAxisPickPosition, y),
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.ZAxisPickPosition, z)),
                CreateGroup("Place",
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.XAxisPlacePosition, x),
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.YAxisPlacePosition, y),
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.ZAxisPlacePosition, z)),
                CreateGroup("Inspect 1",
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.XAxisInspectPosition1, x),
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.YAxisInspectionPosition1, y),
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.ZAxisInspectionPosition1, z)),
                CreateGroup("Inspect 2",
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.XAxisInspectPosition2, x),
                    manager.CreatePositionPoint(1, r => r.TransferRecipe.YAxisInspectionPosition2, y),
                    manager.CreatePositionPoint(2, r => r.TransferRecipe.ZAxisInspectionPosition2, z)),
            };
        }
        private static MultiPointPosition CreateGroup(string name, params PositionPoint[] points) => new()
        {
            Name = name,
            Points = new ObservableCollection<PositionPoint>(points)
        };
        #endregion

        #region Private Fields
        private readonly RecipeSelector _recipeSelector;
        private readonly Devices _devices;

        private Dictionary<string, UnitTeachingViewModel> _unitTeachingVMs;
        #endregion
    }
}
