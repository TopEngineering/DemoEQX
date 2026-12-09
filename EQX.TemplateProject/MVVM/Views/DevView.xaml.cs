using System;
using System.Windows.Controls;
using System.Windows.Threading;
using EQX.TemplateProject.MVVM.ViewModels;

namespace EQX.TemplateProject.MVVM.Views
{
    public partial class DevView : UserControl
    {
        private readonly DispatcherTimer _refreshTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };

        public DevView()
        {
            InitializeComponent();
            _refreshTimer.Tick += (_, _) => RefreshIO();
            Loaded += (_, _) => { RefreshIO(); _refreshTimer.Start(); };
            Unloaded += (_, _) => _refreshTimer.Stop();
        }

        private void RefreshIO()
        {
            if (DataContext is not DevViewModel vm) return;
            vm.Devices.Cylinders.TransferCylinder1.UpdateIOStatus();
            vm.Devices.Cylinders.TransferCylinder2.UpdateIOStatus();
            foreach (var output in vm.Devices.Outputs.All) output.RaiseValueUpdated();
        }
    }
}
