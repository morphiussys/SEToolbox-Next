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
            _viewModel.SelectEntitiesRequested += OnSelectEntitiesRequested;
            DataContext = _viewModel;
            Loaded += async (_, __) => await _viewModel.InitializeAsync();
        }

        private void OnSelectEntitiesRequested(System.Collections.Generic.IReadOnlyCollection<long> ids)
        {
            var idSet = new System.Collections.Generic.HashSet<long>(ids);
            EntityList.SelectedItems.Clear();
            object first = null;
            foreach (var item in _viewModel.FilteredEntities)
            {
                if (idSet.Contains(item.EntityId))
                {
                    EntityList.SelectedItems.Add(item);
                    if (first == null) first = item;
                }
            }
            if (first != null)
                EntityList.ScrollIntoView(first);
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
                    case Key.D5:
                        StudioTabs.SelectedIndex = 4;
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
                    case Key.K:
                        OpenCommandPalette();
                        e.Handled = true;
                        break;
                    case Key.S:
                        if (_viewModel.SaveWorldCommand.CanExecute(null))
                            _viewModel.SaveWorldCommand.Execute(null);
                        e.Handled = true;
                        break;
                    case Key.Z:
                        if (_viewModel.UndoCommand.CanExecute(null))
                            _viewModel.UndoCommand.Execute(null);
                        e.Handled = true;
                        break;
                    case Key.Y:
                        if (_viewModel.RedoCommand.CanExecute(null))
                            _viewModel.RedoCommand.Execute(null);
                        e.Handled = true;
                        break;
                    case Key.G:
                        if (_viewModel.CopyGpsCommand.CanExecute(null))
                            _viewModel.CopyGpsCommand.Execute(null);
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

        private void CommandPaletteButton_Click(object sender, RoutedEventArgs e) => OpenCommandPalette();

        private void OpenCommandPalette()
        {
            var commands = new System.Collections.Generic.List<StudioPaletteCommand>
            {
                new StudioPaletteCommand { Category = "World", Name = "Load Selected World", Command = _viewModel.LoadWorldCommand },
                new StudioPaletteCommand { Category = "World", Name = "Browse World (Sandbox.sbc)...", Shortcut = "Ctrl+O", DirectAction = BrowseWorld },
                new StudioPaletteCommand { Category = "World", Name = "Save World", Shortcut = "Ctrl+S", Command = _viewModel.SaveWorldCommand },
                new StudioPaletteCommand { Category = "World", Name = "World Diagnostics & Cleanup...", Shortcut = "Ctrl+Shift+D", DirectAction = OpenDiagnostics },
                new StudioPaletteCommand { Category = "Edit", Name = "Undo", Shortcut = "Ctrl+Z", Command = _viewModel.UndoCommand },
                new StudioPaletteCommand { Category = "Edit", Name = "Redo", Shortcut = "Ctrl+Y", Command = _viewModel.RedoCommand },
                new StudioPaletteCommand { Category = "Library", Name = "Blueprint Library Browser...", Shortcut = "Ctrl+B", DirectAction = OpenBlueprints },
                new StudioPaletteCommand { Category = "Tools", Name = "Import / Export / Create...", Shortcut = "Ctrl+Shift+E", DirectAction = OpenImportExport },
                new StudioPaletteCommand { Category = "Options", Name = "Studio Settings...", Shortcut = "Ctrl+,", DirectAction = OpenSettings },

                new StudioPaletteCommand { Category = "View", Name = "Focus Entity Search", Shortcut = "Ctrl+F", DirectAction = () => { EntitySearchBox.Focus(); EntitySearchBox.SelectAll(); } },
                new StudioPaletteCommand { Category = "View", Name = "Overview Tab", Shortcut = "Ctrl+1", DirectAction = () => StudioTabs.SelectedIndex = 0 },
                new StudioPaletteCommand { Category = "View", Name = "Cubes Tab", Shortcut = "Ctrl+2", DirectAction = () => StudioTabs.SelectedIndex = 1 },
                new StudioPaletteCommand { Category = "View", Name = "3D Preview Tab", Shortcut = "Ctrl+3", DirectAction = () => StudioTabs.SelectedIndex = 2 },
                new StudioPaletteCommand { Category = "View", Name = "Customizer Tab", Shortcut = "Ctrl+4", DirectAction = () => StudioTabs.SelectedIndex = 3 },
                new StudioPaletteCommand { Category = "View", Name = "Construction Tab", Shortcut = "Ctrl+5", DirectAction = () => StudioTabs.SelectedIndex = 4 },

                new StudioPaletteCommand { Category = "Filter", Name = "Show All Entities", Command = _viewModel.SetKindFilterCommand, Parameter = "All" },
                new StudioPaletteCommand { Category = "Filter", Name = "Show Grids Only", Command = _viewModel.SetKindFilterCommand, Parameter = "Grids" },
                new StudioPaletteCommand { Category = "Filter", Name = "Show Planets Only", Command = _viewModel.SetKindFilterCommand, Parameter = "Planets" },
                new StudioPaletteCommand { Category = "Filter", Name = "Show Voxels Only", Command = _viewModel.SetKindFilterCommand, Parameter = "Voxels" },
                new StudioPaletteCommand { Category = "Filter", Name = "Show Players Only", Command = _viewModel.SetKindFilterCommand, Parameter = "Players" },

                new StudioPaletteCommand { Category = "Selection", Name = "Copy GPS", Shortcut = "Ctrl+G", Command = _viewModel.CopyGpsCommand },
                new StudioPaletteCommand { Category = "Selection", Name = "Delete Selected", Command = _viewModel.DeleteEntityCommand },
                new StudioPaletteCommand { Category = "Selection", Name = "Group Move Selected", Command = _viewModel.GroupMoveCommand },

                new StudioPaletteCommand { Category = "Grid", Name = "Repair Selected Grid(s)", Command = _viewModel.RepairGridCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Stop Velocity (Zero)", Command = _viewModel.StopGridCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Snap Above Nearest Planet (+150m)", Command = _viewModel.SnapToPlanetCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Convert to Ship", Command = _viewModel.ConvertToShipCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Convert to Station", Command = _viewModel.ConvertToStationCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Convert Armor to Heavy", Command = _viewModel.ConvertHeavyArmorCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Convert Armor to Light", Command = _viewModel.ConvertLightArmorCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Set All Blocks 100% Build", Command = _viewModel.SetGrid100BuildCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Set All Blocks 0% Framework", Command = _viewModel.SetGrid0BuildCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Enable Inertia Tensor", Command = _viewModel.EnableInertiaTensorCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Select Joined Grids (Mechanical)", Command = _viewModel.SelectJoinedMechanicalCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Select Joined Grids (All / Connectors)", Command = _viewModel.SelectJoinedAllCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Rotate Grid +90° Pitch (X)", Command = _viewModel.RotatePitchCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Rotate Grid +90° Yaw (Y)", Command = _viewModel.RotateYawCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Rotate Grid +90° Roll (Z)", Command = _viewModel.RotateRollCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Mirror Grid X", Command = _viewModel.MirrorGridXCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Merge 2 Selected Grids", Command = _viewModel.MergeGridsCommand },
                new StudioPaletteCommand { Category = "Voxel", Name = "Merge 2 Selected Asteroids", Command = _viewModel.MergeVoxelsCommand },
                new StudioPaletteCommand { Category = "Planet", Name = "Regenerate Selected Planet", Command = _viewModel.RegeneratePlanetCommand },
                new StudioPaletteCommand { Category = "Grid", Name = "Apply Armor Skin", Command = _viewModel.ApplySkinCommand },

                new StudioPaletteCommand { Category = "Cube", Name = "Delete Selected Cube", Command = _viewModel.DeleteSelectedCubeCommand },
                new StudioPaletteCommand { Category = "Cube", Name = "Neutralize Cube Owner", Command = _viewModel.NeutralizeCubeOwnerCommand },
                new StudioPaletteCommand { Category = "Cube", Name = "Set Cube 100% Build", Command = _viewModel.CompleteCubeBuildCommand },
                new StudioPaletteCommand { Category = "Cube", Name = "Set Cube 0% Framework", Command = _viewModel.SkeletonCubeBuildCommand }
            };

            var win = new CommandPaletteWindow(commands) { Owner = this };
            win.ShowDialog();
        }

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
