using EarTrumpet.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EarTrumpet.UI.Controls
{
    public partial class BrightnessSectionControl : UserControl
    {
        public BrightnessSectionControl()
        {
            InitializeComponent();
        }

        private void OnMasterRowMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is BrightnessSectionViewModel vm)
            {
                vm.IncrementMasterBrightness(e.Delta);
                e.Handled = true;
            }
        }

        private void OnMonitorRowMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DataContext is BrightnessSectionViewModel sectionVm &&
                sender is FrameworkElement element &&
                element.DataContext is MonitorBrightnessViewModel monitorVm)
            {
                sectionVm.IncrementMonitorBrightness(monitorVm, e.Delta);
                e.Handled = true;
            }
        }
    }
}
