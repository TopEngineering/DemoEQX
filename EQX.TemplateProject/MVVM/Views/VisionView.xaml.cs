using EQX.Core.Vision.Algorithms;
using EQX.TemplateProject.MVVM.ViewModels;
using EQX.Vision.Algorithms;
using EQX.VisionUI.WPF.Controls;
using EQX.VisionUI.WPF.MVVM.Views.VisionToolEditParameterViews;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace EQX.TemplateProject.MVVM.Views
{
    public partial class VisionView : UserControl
    {
        public VisionView()
        {
            InitializeComponent();
            Loaded += (_, _) => (DataContext as VisionViewModel)?.Activate();
        }

        private void FlowView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2 || DataContext is not VisionViewModel { CanEdit: true }) return;
            for (var element = e.OriginalSource as DependencyObject; element != null;
                element = element is FrameworkContentElement content ? content.Parent : VisualTreeHelper.GetParent(element))
            {
                if (element is not VisionToolDragModeView { DataContext: IVisionTool tool }) continue;
                e.Handled = true;
                OpenToolSettings(tool);
                return;
            }
        }

        private void OpenToolSettings(IVisionTool tool)
        {
            try
            {
                var existing = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => ReferenceEquals(w.Tag, tool));
                if (existing != null) { existing.Activate(); return; }

                FrameworkElement editor = tool switch
                {
                    FindBlobTool => new FindBlobToolView(),
                    GrabTool => new GrabToolSettingsView(),
                    InputTool => new InputToolEditParameterView(),
                    OutputTool => new OutputToolEditParameterView(),
                    _ => new ContentControl
                    {
                        Content = tool,
                        ContentTemplate = Application.Current.TryFindResource(new DataTemplateKey(tool.GetType())) as DataTemplate
                            ?? (DataTemplate)Application.Current.FindResource("SettingView")
                    }
                };
                editor.DataContext = tool;
                var window = new Window
                {
                    Title = tool.Name + " - Settings",
                    Tag = tool,
                    Content = editor,
                    Owner = Window.GetWindow(this),
                    Width = 1100,
                    Height = 750,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                window.SetBinding(IsEnabledProperty, new Binding(nameof(VisionViewModel.CanEdit)) { Source = DataContext });
                window.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Vision tool settings", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
