using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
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
                    case Key.D4:
                        StudioTabs.SelectedIndex = 3;
                        e.Handled = true;
                        break;
                    case Key.B:
                        OpenBlueprints();
                        e.Handled = true;
                        break;
                    case Key.O:
                        BrowseWorld();
                        e.Handled = true;
                        break;
                    case Key.OemComma:
                        OpenSettings();
                        e.Handled = true;
                        break;
                }
            }
            else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.D)
            {
                OpenDiagnostics();
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.E)
            {
                OpenImportExport();
                e.Handled = true;
            }
        }

        private void BlueprintsButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenBlueprints();
        }

        private void ImportExportButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenImportExport();
        }

        private void DiagnosticsButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenDiagnostics();
        }

        private void EntityList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _viewModel.UpdateSelectedEntities(EntityList.SelectedItems);
        }

        private void BrowseWorld_Click(object sender, RoutedEventArgs e) => BrowseWorld();

        private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

        private async void BrowseWorld()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Space Engineers World (Sandbox.sbc)",
                Filter = "Space Engineers Save (Sandbox.sbc)|Sandbox.sbc|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
                await _viewModel.LoadWorldFromFileAsync(dlg.FileName);
        }

        private void OpenSettings()
        {
            var win = new SettingsWindow(_viewModel) { Owner = this };
            win.ShowDialog();
        }

        private void OpenBlueprints()
        {
            var win = new BlueprintWindow(_viewModel) { Owner = this };
            win.ShowDialog();
        }

        private void OpenImportExport()
        {
            if (!_viewModel.Session.IsWorldLoaded)
            {
                _viewModel.StatusText = "Load a world first to Import, Export, or Create.";
                return;
            }
            var win = new ImportExportWindow(_viewModel) { Owner = this };
            win.ShowDialog();
        }

        private void OpenDiagnostics()
        {
            if (!_viewModel.Session.IsWorldLoaded)
            {
                _viewModel.StatusText = "Load a world first to run World Tools.";
                return;
            }
            var win = new DiagnosticsWindow(_viewModel) { Owner = this };
            win.ShowDialog();
        }
    }
}
