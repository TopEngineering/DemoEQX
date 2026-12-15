using CommunityToolkit.Mvvm.Input;
using EQX.Core.Common;
using EQX.Core.LightController;
using EQX.Core.Vision;
using EQX.Core.Vision.Algorithms;
using EQX.Core.Vision.Grabber;
using EQX.TemplateProject.Defines.Vision;
using EQX.TemplateProject.Process;
using EQX.TemplateProject.Recipe;
using EQX.TemplateProject.Services;
using EQX.UI.Controls;
using EQX.Vision.Algorithms;
using EQX.Vision.Algorithms.Helpers;
using EQX.Vision.Grabber;
using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace EQX.TemplateProject.MVVM.ViewModels
{
    public class VisionViewModel : ViewModelBase
    {
        private readonly RecipeSelector _recipeSelector;
        private readonly IConfiguration _configuration;
        private readonly ILightController _light;
        private readonly IVisionFlowRepository _visionFlowRepository;
        private readonly CVisionAlignResults? _visionResults;
        private readonly ICamera? _camera;
        private readonly Dictionary<IVisionFlow, BitmapSource?> _previews = new();
        private bool isActive;
        private string busyMessage = string.Empty;
        private IVisionFlow selectedVisionFlow;
        private string statusMessage = "Simulation: select Load Image, then Run to test the flow";
        private BitmapSource? previewImage;

        public IEnumerable<IVisionFlow> VisionFlows => _visionFlowRepository.GetAll();
        public List<IVisionTool> VisionTools { get; }
        public MachineStatus MachineStatus { get; }
        public VisionRecipe Recipe { get; }
        public string StatusMessage { get => statusMessage; private set => SetProperty(ref statusMessage, value); }
        public BitmapSource? PreviewImage { get => previewImage; private set => SetProperty(ref previewImage, value); }
        public string LightStatus => _light.GetLightStatus(1) ? "Simulation Light: ON" : "Simulation Light: OFF";
        public bool IsBusy => VisionFlows.Any(flow => flow.State == ERunState.Running);
        public bool CanEdit => MachineStatus.IsStandByProcessMode && !IsBusy && !IsSaving;
        public bool IsSaving => BusyMessage.Length > 0;
        public string BusyMessage
        {
            get => busyMessage;
            private set
            {
                if (!SetProperty(ref busyMessage, value)) return;
                OnPropertyChanged(nameof(IsSaving));
                OnPropertyChanged(nameof(CanEdit));
            }
        }
        public IVisionFlow SelectedVisionFlow
        {
            get => selectedVisionFlow;
            set
            {
                if (value == null || !SetProperty(ref selectedVisionFlow, value)) return;
                RefreshPreview(value);
            }
        }

        public IRelayCommand<IVisionFlow> VisionFlowSelectCommand { get; }
        public IRelayCommand LightOnCommand { get; }
        public IRelayCommand LightOffCommand { get; }
        public IRelayCommand SaveSettingsCommand { get; }
        public IRelayCommand LoadImageCommand { get; }
        public IRelayCommand LoadFolderCommand { get; }
        public IRelayCommand SaveFlowCommand { get; }
        public IRelayCommand LoadFlowCommand { get; }
        public IRelayCommand ImportFlowCommand { get; }
        public IRelayCommand ExportFlowCommand { get; }

        public VisionViewModel(RecipeSelector recipeSelector, MachineStatus machineStatus,
            IConfiguration configuration, IVisionFlowRepository visionFlowRepository,
            IVisionToolRepository visionToolRepository, ILightController lightController,
            CVisionAlignResults? visionResults = null, ICamera? camera = null)
        {
            Name = "Vision";
            Log = LogManager.GetLogger(nameof(VisionViewModel));
            MachineStatus = machineStatus;
            Recipe = recipeSelector.CurrentRecipe.VisionRecipe;
            _recipeSelector = recipeSelector;
            _configuration = configuration;
            _visionFlowRepository = visionFlowRepository;
            _light = lightController;
            _visionResults = visionResults;
            _camera = camera;
            VisionTools = visionToolRepository.GetAll().ToList();
            if (VisionTools.Count == 0)
                VisionTools.AddRange(new IVisionTool[]
                {
                    new InputTool(), new OutputTool(), new GrabTool(), new ShowImageTool(),
                    new ConvertColorTool(), new ThresholdTool(), new AdaptiveThresholdTool(),
                    new SmoothingTool(), new ErodeTool(), new DilateTool(), new InRangeTool(), new FindBlobTool(),
                    new PMAlignTool(), new FixtureTool(), new FindLineTool(), new FindCircleTool(),
                    new FindEllipseTool(), new IntersectLineLineTool(), new ScriptTool(),
                    new ConvertMatToCogImage(), new ConvertCogImageToMat(),
                    new EQX.Vision.Algorithms.Tool.CogTool.CognexPMAlignTool(),
                    new EQX.Vision.Algorithms.Tool.CogTool.CognexFindBlobTool(),
                    new EQX.Vision.Algorithms.Tool.CogTool.CognexFindLineTool(),
                    new EQX.Vision.Algorithms.Tool.CogTool.CognexFindCircleTool()
                });
            bool hasExistingFlows = VisionFlows.Any();
            if (!hasExistingFlows)
                _visionFlowRepository.Init(new List<IVisionFlow>
                {
                    CreateDefaultFlow("Picker 1"), CreateDefaultFlow("Picker 2")
                });
            selectedVisionFlow = VisionFlows.First();

            VisionFlowSelectCommand = new RelayCommand<IVisionFlow>(flow =>
            {
                if (flow != null) SelectedVisionFlow = flow;
            });
            LightOnCommand = new RelayCommand(() => Execute(() => SetLight(true)));
            LightOffCommand = new RelayCommand(() => Execute(() => SetLight(false)));
            SaveSettingsCommand = new RelayCommand(() => Execute(() =>
            {
                if (!Confirm("Save Vision settings in the current recipe?")) return;
                _recipeSelector.Save();
                SetStatus("Recipe saved");
            }));
            LoadImageCommand = new RelayCommand(() => Execute(() =>
            {
                var dialog = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff" };
                if (dialog.ShowDialog() == true) LoadImageFromFile(dialog.FileName);
            }));
            LoadFolderCommand = new RelayCommand(() => Execute(() =>
            {
                var dialog = new OpenFolderDialog { Title = "Select Vision Image Folder" };
                if (dialog.ShowDialog() == true) LoadFolderFromPath(dialog.FolderName);
            }));
            SaveFlowCommand = new AsyncRelayCommand(() => ExecuteAsync("Saving flow...", () => SaveFlowAsync(GetFlowPath())));
            LoadFlowCommand = new AsyncRelayCommand(() => ExecuteAsync("Loading flow...", () =>
                Confirm("Reload the current recipe flow and discard unsaved changes?")
                    ? LoadFlowAsync(GetFlowPath()) : Task.CompletedTask));
            ImportFlowCommand = new AsyncRelayCommand(() => ExecuteAsync("Importing flow...", () =>
            {
                var dialog = new OpenFileDialog { Filter = "Vision flow|*.json" };
                return dialog.ShowDialog() == true && Confirm("Import flow and discard unsaved changes?")
                    ? LoadFlowAsync(dialog.FileName) : Task.CompletedTask;
            }));
            ExportFlowCommand = new AsyncRelayCommand(() => ExecuteAsync("Exporting flow...", () =>
            {
                var dialog = new SaveFileDialog { Filter = "Vision flow|*.json", DefaultExt = ".json", FileName = SelectedVisionFlow.Name.Replace(" ", "") };
                return dialog.ShowDialog() == true ? SaveFlowAsync(dialog.FileName) : Task.CompletedTask;
            }));
            if (!hasExistingFlows) LoadRecipeFlows();
            Activate();
        }

        public void Activate()
        {
            if (!isActive)
            {
                isActive = true;
                MachineStatus.PropertyChanged += MachineStatusChanged;
                _recipeSelector.PropertyChanged += RecipeChanged;
                foreach (var flow in VisionFlows)
                {
                    if (flow is INotifyPropertyChanged observable) observable.PropertyChanged += FlowStateChanged;
                    flow.VisionFlowRunFinished += FlowFinished;
                }
            }
            SelectedVisionFlow = VisionFlows.FirstOrDefault(f => f.Name == SelectedVisionFlow.Name) ?? VisionFlows.First();
            RefreshPreview(SelectedVisionFlow);
            OnPropertyChanged(nameof(CanEdit));
        }

        private void MachineStatusChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MachineStatus.IsStandByProcessMode)) OnPropertyChanged(nameof(CanEdit));
        }

        private void RecipeChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(RecipeSelector.RecipeSetting) && CanEdit) LoadRecipeFlows();
        }

        public override void Dispose()
        {
            isActive = false;
            MachineStatus.PropertyChanged -= MachineStatusChanged;
            _recipeSelector.PropertyChanged -= RecipeChanged;
            foreach (var flow in VisionFlows)
            {
                if (flow is INotifyPropertyChanged observable) observable.PropertyChanged -= FlowStateChanged;
                flow.VisionFlowRunFinished -= FlowFinished;
            }
            _previews.Clear();
            base.Dispose();
        }

        private static IVisionFlow CreateDefaultFlow(string name)
        {
            var flow = new VisionFlow(name);
            var grab = new GrabTool();
            grab.Parameters["IsUseCamera"] = false;
            flow.VisionTools.Add(grab);
            flow.FlowDescription.VisionToolDescriptions.Add(new VisionToolDescription(grab, new EQX.Vision.Algorithms.Point(280, 80)));
            var output = flow.VisionTools.OfType<OutputTool>().Single();
            flow.VisionToolConnections.Add(new VisionToolConnection(grab.Id, output.Id,
                grab.Outputs.Keys!.Single(k => k.Key == "Image8Grey").Id,
                output.Inputs.Keys!.Single(k => k.Key == "Image8Grey").Id));
            return flow;
        }

        private void ReplaceFlow(IVisionFlow current, IVisionFlow loaded)
        {
            var flows = VisionFlows.ToList();
            int index = flows.IndexOf(current);
            if (index < 0) throw new InvalidOperationException("The flow is no longer in the repository.");
            var selected = SelectedVisionFlow == current ? loaded : SelectedVisionFlow;
            ((VisionFlow)loaded).Name = current.Name;
            var camera = current.VisionTools.OfType<GrabTool>().FirstOrDefault()?.Camera;
            if (camera != null && loaded.VisionTools.OfType<GrabTool>().FirstOrDefault() is { } grab)
                grab.Camera = camera;
            if (current is INotifyPropertyChanged old) old.PropertyChanged -= FlowStateChanged;
            current.VisionFlowRunFinished -= FlowFinished;
            _previews.Remove(current);
            if (isActive)
            {
                if (loaded is INotifyPropertyChanged observable) observable.PropertyChanged += FlowStateChanged;
                loaded.VisionFlowRunFinished += FlowFinished;
            }
            flows[index] = loaded;
            _visionFlowRepository.Init(flows);
            OnPropertyChanged(nameof(VisionFlows));
            SelectedVisionFlow = selected;
        }

        private void FlowStateChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(IVisionFlow.State)) return;
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanEdit));
            });
        }

        private void FlowFinished(object sender, IObjectCollection outputs)
        {
            var flow = (IVisionFlow)sender;
            var keys = outputs?.Keys ?? flow.Outputs?.Keys;
            BitmapSource? bitmap = null;
            if (keys?.FirstOrDefault(k => k.Key == "AnnotatedImage")?.Value is Mat annotated && !annotated.IsDisposed && !annotated.Empty())
                bitmap = CreateBitmap(annotated);
            else if (keys?.FirstOrDefault(k => k.Type == typeof(Mat))?.Value is Mat mat && !mat.IsDisposed && !mat.Empty())
                bitmap = CreateBitmap(mat);
            else if (keys?.FirstOrDefault(k => k.Type == typeof(Image8Grey))?.Value is Image8Grey gray && !gray.IsDisposed && gray.Width > 0)
            {
                using var grayMat = gray.ToMat();
                bitmap = CreateBitmap(grayMat);
            }

            double scale = Recipe.UnderVision_PixelSize > 0 ? Recipe.UnderVision_PixelSize / 1000.0 : 1.0;
            double offsetX = 0, offsetY = 0, offsetT = 0;
            bool hasResult = false;
            if (keys?.FirstOrDefault(k => k.Key == "OffsetX_px")?.Value is double ox && double.IsFinite(ox))
            {
                offsetX = ox * scale;
                hasResult = true;
            }
            if (keys?.FirstOrDefault(k => k.Key == "OffsetY_px")?.Value is double oy && double.IsFinite(oy))
            {
                offsetY = oy * scale;
                hasResult = true;
            }
            if (keys?.FirstOrDefault(k => k.Key == "Rotation_deg")?.Value is double rot && double.IsFinite(rot))
            {
                offsetT = rot;
                hasResult = true;
            }
            var validKey = keys?.FirstOrDefault(k => k.Key == "IsValidResult");
            if (validKey != null) hasResult = true;
            EVisionJudge judge = validKey?.Value is true ? EVisionJudge.OK : EVisionJudge.NG;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!isActive || !VisionFlows.Contains(flow)) return;
                _previews[flow] = bitmap;
                if (MachineStatus.IsStandByProcessMode && bitmap != null && _visionResults != null)
                {
                    var targetResult = string.Equals(flow.Name, "Picker 1", StringComparison.OrdinalIgnoreCase)
                        ? _visionResults.VisionAlignResult1
                        : string.Equals(flow.Name, "Picker 2", StringComparison.OrdinalIgnoreCase)
                            ? _visionResults.VisionAlignResult2
                            : null;
                    if (targetResult != null)
                    {
                        if (hasResult)
                            targetResult.UpdatePreview(bitmap, offsetX, offsetY, offsetT, judge, targetResult.ImageName);
                        else
                            targetResult.UpdatePreview(bitmap, targetResult.X, targetResult.Y, targetResult.T, targetResult.Judge, targetResult.ImageName);
                    }
                }
                if (flow != SelectedVisionFlow && MachineStatus.IsStandByProcessMode) return;
                var error = flow.VisionTools.FirstOrDefault(t => !string.IsNullOrEmpty(t.ErrorMessage))?.ErrorMessage;
                StatusMessage = !string.IsNullOrEmpty(error) ? $"{flow.Name} tool error: {error}"
                    : flow.State != ERunState.Done ? $"{flow.Name} flow error: {flow.ErrorMessage}"
                    : $"{flow.Name}: completed ({flow.ExecuteTime} ms)";
                if (string.IsNullOrEmpty(error) && flow.State == ERunState.Done) Log.Info($"Flow '{flow.Name}' completed in {flow.ExecuteTime} ms.");
                else Log.Error($"Flow '{flow.Name}' failed: {StatusMessage}");
                PreviewImage = bitmap;
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanEdit));
            });
        }

        private void RefreshPreview(IVisionFlow flow)
        {
            if (!_previews.TryGetValue(flow, out var bitmap) && flow.State != ERunState.Running)
            {
                var keys = flow.Outputs?.Keys;
                if (keys?.FirstOrDefault(k => k.Key == "AnnotatedImage")?.Value is Mat annotated && !annotated.IsDisposed && !annotated.Empty())
                    bitmap = CreateBitmap(annotated);
                else if (keys?.FirstOrDefault(k => k.Type == typeof(Mat))?.Value is Mat mat && !mat.IsDisposed && !mat.Empty())
                    bitmap = CreateBitmap(mat);
                else if (keys?.FirstOrDefault(k => k.Type == typeof(Image8Grey))?.Value is Image8Grey gray && !gray.IsDisposed && gray.Width > 0)
                {
                    using var grayMat = gray.ToMat();
                    bitmap = CreateBitmap(grayMat);
                }
                _previews[flow] = bitmap;
            }
            PreviewImage = bitmap;
            StatusMessage = $"{flow.Name}: {flow.State}";
        }

        private void SetPreview(Mat? image)
        {
            _previews[SelectedVisionFlow] = PreviewImage = CreateBitmap(image);
        }

        private static BitmapSource? CreateBitmap(Mat? image)
        {
            if (image == null || image.IsDisposed || image.Empty()) return null;
            var bitmap = image.ToBitmapSource();
            bitmap.Freeze();
            return bitmap;
        }

        public void LoadImageFromFile(string path)
        {
            if (!CanEdit) return;
            using var image = EQX.TemplateProject.Services.VisionImageFiles.Read(path);
            var grab = ConfigureGrab(useFolder: false);
            grab.Parameters["ImagePath"] = EQX.TemplateProject.Services.VisionImageFiles.PrepareFile(path);
            if (_camera is SimulationCamera simCamera)
            {
                simCamera.SimulationImageDirectory = EQX.TemplateProject.Services.VisionImageFiles.PrepareSimulationBmpFile(path);
            }
            SetPreview(image);
            SetStatus($"{SelectedVisionFlow.Name}: {Path.GetFileName(path)}. Select Run to execute the flow.");
        }
        public void LoadFolderFromPath(string folderPath)
        {
            if (!CanEdit) return;
            var files = EQX.TemplateProject.Services.VisionImageFiles.GetImages(folderPath);
            using var image = EQX.TemplateProject.Services.VisionImageFiles.Read(files[0]);
            var grab = ConfigureGrab(useFolder: true);
            grab.Parameters["FolderPath"] = EQX.TemplateProject.Services.VisionImageFiles.PrepareFolder(folderPath, files);
            grab.Parameters["FolderIndex"] = 0;
            if (_camera is SimulationCamera simCamera)
            {
                simCamera.SimulationImageDirectory = EQX.TemplateProject.Services.VisionImageFiles.PrepareSimulationBmpFolder(folderPath, files);
            }

            SetPreview(image);
            SetStatus($"{SelectedVisionFlow.Name}: folder '{Path.GetFullPath(folderPath)}' ({files.Length} images). Ready for Run / Simulation DryRun.");
        }
        private GrabTool ConfigureGrab(bool useFolder)
        {
            var grab = SelectedVisionFlow.VisionTools.OfType<GrabTool>().FirstOrDefault()
                ?? throw new InvalidOperationException("The flow has no GrabTool. Add a GrabTool from ToolList first.");
            grab.Parameters["IsUseCamera"] = false;
            grab.Parameters["IsUseDataBase"] = true;
            grab.Parameters["IsUseFolder"] = useFolder;
            grab.Parameters["ReadMode"] = ImreadModes.Grayscale;
            return grab;
        }

        public void SaveFlowToFile(string path)
        {
            if (!CanEdit) return;
            WriteFlow(SelectedVisionFlow, path);
            SetStatus($"Flow '{SelectedVisionFlow.Name}' saved: {path}");
        }

        private static void WriteFlow(IVisionFlow flow, string path)
        {
            if (flow is VisionFlow editable && !editable.CompileScript().Success)
                throw new InvalidOperationException($"Cannot save the flow because its script is invalid: {flow.ErrorMessage}");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            string temporary = path + ".tmp";
            try
            {
                SerializeHelper.SaveVisionFlow(flow, temporary);
                File.Move(temporary, path, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public void LoadFlowFromFile(string path)
        {
            if (!CanEdit) return;
            var flow = SerializeHelper.LoadVisionFlow(path);
            ApplyLoadedFlow(SelectedVisionFlow, flow, path);
        }

        private void ApplyLoadedFlow(IVisionFlow current, IVisionFlow flow, string path)
        {
            ReplaceFlow(current, flow);
            SetStatus($"Flow '{flow.Name}' loaded: {path}. Check the GrabTool image path after moving files.");
        }

        private async Task SaveFlowAsync(string path)
        {
            var flow = SelectedVisionFlow;
            await Task.Run(() => WriteFlow(flow, path));
            SetStatus($"Flow '{flow.Name}' saved: {path}");
        }

        private async Task LoadFlowAsync(string path)
        {
            var current = SelectedVisionFlow;
            ApplyLoadedFlow(current, await Task.Run(() => SerializeHelper.LoadVisionFlow(path)), path);
        }

        private static bool Confirm(string message) => MessageBoxEx.ShowDialog(message) == true;

        private void Execute(Action action)
        {
            if (!CanEdit) return;
            try { action(); }
            catch (Exception ex) { ReportError(ex); }
        }

        private async Task ExecuteAsync(string message, Func<Task> action)
        {
            if (!CanEdit) return;
            BusyMessage = message;
            try { await action(); }
            catch (Exception ex) { ReportError(ex); }
            finally { BusyMessage = string.Empty; }
        }

        private void SetLight(bool enabled)
        {
            if (!_light.IsConnected && !_light.Connect())
                throw new InvalidOperationException("Could not connect to the light controller.");
            bool updated;
            if (enabled)
                updated = _light.SetLightLevel(1, Recipe.UnderVision_LightLevel) && _light.SetLightStatus(1, true);
            else
                updated = _light.SetLightStatus(1, false) && _light.SetLightLevel(1, 0);
            if (!updated)
                throw new InvalidOperationException("Could not update the light controller.");
            OnPropertyChanged(nameof(LightStatus));
            SetStatus($"Simulation light {(enabled ? "ON" : "OFF")}, level {(enabled ? Recipe.UnderVision_LightLevel : 0)}.");
        }

        private void SetStatus(string message)
        {
            StatusMessage = message;
            Log.Info(message);
        }

        private void ReportError(Exception exception)
        {
            StatusMessage = $"Vision operation failed: {exception.GetBaseException().Message}";
            Log.Error("Vision operation failed.", exception);
        }

        private string GetFlowPath(string? head = null)
        {
            string? root = _configuration["Folders:RecipeFolder"];
            string? recipe = _recipeSelector.RecipeSetting.CurrentRecipe;
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(recipe))
                throw new InvalidOperationException("No recipe selected. Select a recipe in Data or use Export Flow to save a separate file.");
            return Path.Combine(root, recipe, "VisionFlow", (head ?? SelectedVisionFlow.Name).Replace(" ", "") + ".json");
        }

        private void LoadRecipeFlows()
        {
            if (string.IsNullOrWhiteSpace(_recipeSelector.RecipeSetting.CurrentRecipe)) return;
            foreach (var current in VisionFlows)
            {
                try
                {
                    string path = GetFlowPath(current.Name);
                    ReplaceFlow(current, File.Exists(path) ? SerializeHelper.LoadVisionFlow(path) : CreateDefaultFlow(current.Name));
                }
                catch (Exception ex) { ReportError(new InvalidOperationException($"Could not load flow '{current.Name}'.", ex)); }
            }
        }
    }
}
