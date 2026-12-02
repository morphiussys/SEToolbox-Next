using System.Windows.Input;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public partial class MainWindow : FluentWindow
    {
        private readonly StudioViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new StudioViewModel();
            DataContext = _viewModel;
            Loaded += async (_, __) => await _viewModel.InitializeAsync();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                switch (e.Key)
                {
                    case Key.F:
                        EntitySearchBox.Focus();
                        EntitySearchBox.SelectAll();
                        e.Handled = true;
                        break;
                    case Key.D1:
                        StudioTabs.SelectedIndex = 0;
                        e.Handled = true;
                        break;
                    case Key.D2:
                        StudioTabs.SelectedIndex = 1;
                        e.Handled = true;
                        break;
                    case Key.D3:
                        StudioTabs.SelectedIndex = 2;
                        e.Handled = true;
                        break;
                    case Key.B:
                        OpenBlueprints();
                        e.Handled = true;
                        break;
                }
            }
        }

        private void BlueprintsButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenBlueprints();
        }

        private void OpenBlueprints()
        {
            var win = new BlueprintWindow(_viewModel) { Owner = this };
            win.ShowDialog();
        }
    }
}
