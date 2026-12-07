using EQX.Vision.Algorithms;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using System.Windows;
using System.Windows.Controls;

namespace EQX.TemplateProject.MVVM.Views
{
    public partial class GrabToolSettingsView : UserControl
    {
        private bool initializing;
        public GrabToolSettingsView() => InitializeComponent();

        private void Settings_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (DataContext is not GrabTool tool) return;
            initializing = true;
            SourceBox.SelectedIndex = Convert.ToBoolean(tool.Parameters["IsUseCamera"]) ? 2
                : Convert.ToBoolean(tool.Parameters["IsUseFolder"]) ? 1 : 0;
            CameraSource.IsEnabled = tool.Camera != null;
            CameraInfo.Text = tool.Camera == null ? "Simulation: no camera assigned. Select Image file or Image folder." : tool.Camera.Name;
            initializing = false;
            UpdatePanels();
            ShowOutput(tool);
        }

        private void SourceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (initializing || DataContext is not GrabTool tool || SourceBox.SelectedIndex < 0) return;
            tool.Parameters["IsUseCamera"] = SourceBox.SelectedIndex == 2;
            tool.Parameters["IsUseFolder"] = SourceBox.SelectedIndex == 1;
            tool.Parameters["IsUseDataBase"] = SourceBox.SelectedIndex != 2;
            Preview.Source = null;
            UpdatePanels();
        }

        private void UpdatePanels()
        {
            FilePanel.Visibility = SourceBox.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            FolderPanel.Visibility = SourceBox.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            GrabButton.IsEnabled = SourceBox.SelectedIndex != 2 || (DataContext as GrabTool)?.Camera != null;
        }

        private void BrowseImage_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GrabTool tool) return;
            var dialog = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff" };
            if (dialog.ShowDialog() != true) return;
            tool.Parameters["ImagePath"] = dialog.FileName;
            SourceBox.SelectedIndex = 0;
        }

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GrabTool tool) return;
            var dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() != true) return;
            tool.Parameters["FolderPath"] = dialog.FolderName;
            tool.Parameters["FolderIndex"] = 0;
            SourceBox.SelectedIndex = 1;
        }

        private async void Grab_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GrabTool tool) return;
            IsEnabled = false;
            Preview.Source = null;
            try
            {
                if (SourceBox.SelectedIndex == 2 && tool.Camera == null)
                    throw new InvalidOperationException("No camera assigned. Select an image file for Simulation.");
                tool.Parameters["ReadMode"] = ImreadModes.Grayscale;
                await Task.Run(() => tool.RunAsync(5000));
                if (!string.IsNullOrEmpty(tool.ErrorMessage)) throw new InvalidOperationException(tool.ErrorMessage);
                ShowOutput(tool);
                StatusText.Text = "Image acquired. Run the flow in VisionView for the complete inspection.";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
            finally { IsEnabled = true; }
        }

        private void ShowOutput(GrabTool tool)
        {
            Preview.Source = null;
            if (tool.Outputs["Image8Grey"] is not Image8Grey image || image.IsDisposed || image.Width <= 0) return;
            var bitmap = image.ToMat().ToBitmapSource();
            bitmap.Freeze();
            Preview.Source = bitmap;
        }
    }
}
