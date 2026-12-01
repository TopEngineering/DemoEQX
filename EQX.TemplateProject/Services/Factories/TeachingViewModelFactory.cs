using EQX.TemplateProject.Defines.Devices;
using EQX.TemplateProject.MVVM.ViewModels.Teaching;
using EQX.TemplateProject.Recipe;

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
                Recipe = _recipeSelector.CurrentRecipe.TransferRecipe
            };
        }
        #endregion

        #region Private Fields
        private readonly RecipeSelector _recipeSelector;
        private readonly Devices _devices;

        private Dictionary<string, UnitTeachingViewModel> _unitTeachingVMs;
        #endregion
    }
}
