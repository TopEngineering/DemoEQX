using EQX.Core.Recipe;
using EQX.TemplateProject.MVVM.ViewModels;
using EQX.UI.Controls;
using System.Windows.Controls;
using System.Windows.Input;

namespace EQX.TemplateProject.MVVM.Views
{
    public partial class VisionView : UserControl
    {
        public VisionView()
        {
            InitializeComponent();
            Loaded += (_, _) => (DataContext as VisionViewModel)?.Activate();
        }

        private void TextBox_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not TextBox textBox || DataContext is not VisionViewModel viewModel) return;

            bool isLight = string.Equals(textBox.Tag?.ToString(), "Light Value", StringComparison.Ordinal);
            double current = isLight ? viewModel.Recipe.UnderVision_LightLevel : viewModel.Recipe.UnderCamera_ExposureTime;
            var minMax = isLight
                ? new SingleRecipeMinMaxAttribute { Min = 0, Max = 255 }
                : new SingleRecipeMinMaxAttribute { Min = 0, Max = 30000 };

            var dataEditor = new DataEditor(current, minMax);
            if (dataEditor.ShowDialog() != true) return;

            if (isLight)
                viewModel.Recipe.UnderVision_LightLevel = Math.Clamp((int)Math.Round(dataEditor.NewValue), 0, 255);
            else
                viewModel.Recipe.UnderCamera_ExposureTime = Math.Clamp(dataEditor.NewValue, 0, 30000);
        }
    }
}
