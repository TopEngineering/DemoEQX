using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using EQX.Core.Common;
using EQX.Core.InOut;
using EQX.Core.Motion;
using EQX.Core.Recipe;
using EQX.UI.Controls;
using Microsoft.Extensions.DependencyInjection;
using EQX.TemplateProject.Recipe;
using EQX.TemplateProject.Services.Interlock;

namespace EQX.TemplateProject.MVVM.ViewModels.Teaching
{
    public class UnitTeachingViewModel : ViewModelBase, INameable
    {
        private const double MaxJogVelocity = 100.0;
        private bool isSelected;
        private MultiPointPosition? selectedGroupedPosition;
        private JogSpeedLevel? selectedJogSpeed;
        private double incStep = 0.1;

        public UnitTeachingViewModel(string name, RecipeSelector recipeSelector)
        {
            Name = name;
            RecipeSelector = recipeSelector;
            JogSpeedLevels = new()
            {
                new() { Name = $"Low({MaxJogVelocity * 0.1} mm/s)", Ratio = 0.1 },
                new() { Name = $"Mid({MaxJogVelocity * 0.5} mm/s)", Ratio = 0.5 },
                new() { Name = $"High({MaxJogVelocity} mm/s)", Ratio = 1.0 }
            };
            SelectedJogSpeed = JogSpeedLevels[0];

            TeachingPositionButtonCommand = new RelayCommand<MultiPointPosition>(position =>
            {
                if (position != null) SelectedGroupedPosition = position;
            });
            MoveToTarget = new AsyncRelayCommand(MoveToTargetAsync);
            SaveCurrentToTarget = new RelayCommand(() =>
            {
                var position = SelectedGroupedPosition;
                if (position == null || position.Points.Count == 0) return;
                if (MessageBoxEx.ShowDialog($"Save current position to {position.Name}?") != true) return;

                foreach (var point in position.Points)
                {
                    double actual = point.Motion.Status.ActualPosition;
                    if (double.IsFinite(actual))
                        point.FixedPos = actual - point.OffsetPos - point.ModelPos - point.VisionPos;
                }
            });
            StopCommand = new RelayCommand(() =>
            {
                MoveToTarget.Cancel();
                foreach (var motion in Motions) motion.Stop();
            });
            IncMinusCommand = new RelayCommand<IMotion>(motion => motion?.MoveInc(-IncStep));
            IncPlusCommand = new RelayCommand<IMotion>(motion => motion?.MoveInc(IncStep));
            JogNegativeStartCommand = new RelayCommand<IMotion>(motion => Jog(motion, false));
            JogPositiveStartCommand = new RelayCommand<IMotion>(motion => Jog(motion, true));
            JogStopCommand = new RelayCommand<IMotion>(motion => motion?.Stop());
            SaveCommand = new RelayCommand(() =>
            {
                if (MessageBoxEx.ShowDialog($"{(string)Application.Current.Resources["str_Save"]}?") == true)
                    RecipeSelector.Save();
            });
            ReloadCommand = new RelayCommand(() =>
            {
                if (MessageBoxEx.ShowDialog("Reload current recipe? All unsaved recipe changes will be discarded.") == true)
                    RecipeSelector.Load();
            });
        }

        public bool IsSelected
        {
            get => isSelected;
            set => SetProperty(ref isSelected, value);
        }

        public ObservableCollection<ICylinder> Cylinders { get; set; } = new();
        public ObservableCollection<IMotion> Motions { get; set; } = new();
        public ObservableCollection<IDInput> Inputs { get; set; } = new();
        public ObservableCollection<IDOutput> Outputs { get; set; } = new();
        public ObservableCollection<MultiPointPosition> GroupedPositions { get; set; } = new();

        public MultiPointPosition? SelectedGroupedPosition
        {
            get => selectedGroupedPosition;
            set => SetProperty(ref selectedGroupedPosition, value);
        }

        public ObservableCollection<JogSpeedLevel> JogSpeedLevels { get; }

        public JogSpeedLevel? SelectedJogSpeed
        {
            get => selectedJogSpeed;
            set => SetProperty(ref selectedJogSpeed, value);
        }

        public double IncStep
        {
            get => incStep;
            set => SetProperty(ref incStep, value);
        }

        public RecipeSelector RecipeSelector { get; }
        public ICommand TeachingPositionButtonCommand { get; }
        public IAsyncRelayCommand MoveToTarget { get; }
        public ICommand SaveCurrentToTarget { get; }
        public ICommand StopCommand { get; }
        public ICommand IncMinusCommand { get; }
        public ICommand IncPlusCommand { get; }
        public ICommand JogNegativeStartCommand { get; }
        public ICommand JogPositiveStartCommand { get; }
        public ICommand JogStopCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand ReloadCommand { get; }

        private void Jog(IMotion? motion, bool positive)
        {
            if (motion == null) return;
            double ratio = (SelectedJogSpeed ?? JogSpeedLevels[0]).Ratio;
            motion.MoveJog(Math.Min(motion.Parameter.Velocity, MaxJogVelocity) * ratio, positive);
        }

        private async Task MoveToTargetAsync(CancellationToken token)
        {
            var position = SelectedGroupedPosition;
            if (position == null || position.Points.Count == 0) return;

            if (Motions.Any(m => !m.Status.IsMotionOn))
            {
                MessageBoxEx.ShowDialog(
                    (string)Application.Current.Resources["str_TurnOnAllMotionsFirst"],
                    (string)Application.Current.Resources["str_Confirm"]);
                return;
            }

            string moveTo = (string)Application.Current.Resources["str_MoveTo"];
            if (MessageBoxEx.ShowDialog($"{moveTo} {position.Name}?") != true) return;

            var interlock = App.AppHost!.Services.GetRequiredService<InterlockService>();
            if (!interlock.InterlockCheck(Name, position.Name)) return;

            try
            {
                foreach (var group in position.Points.GroupBy(p => p.MovingOrder).OrderBy(g => g.Key))
                {
                    token.ThrowIfCancellationRequested();
                    var points = group.ToList();
                    foreach (var point in points) point.Motion.MoveAbs(point.TargetPos);

                    while (!points.IsOnPosition())
                        await Task.Delay(50, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
        }
    }
}
