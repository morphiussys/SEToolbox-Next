using System.Windows;
using System.Windows.Input;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public partial class BlueprintWindow : FluentWindow
    {
        public BlueprintWindow(StudioViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            Loaded += (_, __) => SearchBox.Focus();
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as StudioViewModel;
            if (vm != null && vm.ImportBlueprintCommand.CanExecute(null))
                Close();
        }

        private void ListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as StudioViewModel;
            if (vm != null && vm.ImportBlueprintCommand.CanExecute(null))
            {
                vm.ImportBlueprintCommand.Execute(null);
                Close();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
