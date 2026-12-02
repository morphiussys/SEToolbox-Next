namespace SEToolbox.Views
{
    using System;
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Data;
    using System.Windows.Input;
    using System.Windows.Shell;
    using SEToolbox.Support;
    using SEToolbox.ViewModels;
    using Wpf.Ui.Controls;

    /// <summary>
    /// Interaction logic for WindowExplorer.xaml
    /// </summary>
    public partial class WindowExplorer : FluentWindow
    {
        public WindowExplorer()
        {
            this.Language = System.Windows.Markup.XmlLanguage.GetLanguage(System.Threading.Thread.CurrentThread.CurrentCulture.IetfLanguageTag);
            InitializeComponent();

            try
            {
                object taskbarList = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090")));
                taskbarList = null;

                TaskbarItemInfo taskbar = new TaskbarItemInfo();
                BindingOperations.SetBinding(taskbar, TaskbarItemInfo.ProgressStateProperty, new Binding("ProgressState"));
                BindingOperations.SetBinding(taskbar, TaskbarItemInfo.ProgressValueProperty, new Binding("ProgressValue"));
                this.TaskbarItemInfo = taskbar;
            }
            catch
            {
                // This is to replace the Xaml code below that implments TaskbarInfoItem, and instead do it through code, so that it can catch a little known error.
                //    System.OutOfMemoryException: Retrieving the COM class factory for component with CLSID {56FDF344-FD6D-11D0-958A-006097C9A090} failed 
                //    due to the following error: 8007000e Not enough storage is available to complete this operation. (Exception from HRESULT: 0x8007000E (E_OUTOFMEMORY)).
                // The cause of this error is unknown, but there have been 4 reported cases of this issue during the life of SEToolbox so far.
                // In this case, the progress bar has been coded to gracefully degrade if this issue occurs.

                //<Window.TaskbarItemInfo>
                //<TaskbarItemInfo ProgressState="{Binding ProgressState}" ProgressValue="{Binding ProgressValue}" />
                //</Window.TaskbarItemInfo>
            }

        }

        public WindowExplorer(object viewModel)
            : this()
        {
            this.DataContext = viewModel;
        }

        private void CommandPaletteButton_Click(object sender, RoutedEventArgs e)
        {
            OpenCommandPalette();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                switch (e.Key)
                {
                    case Key.K:
                        OpenCommandPalette();
                        e.Handled = true;
                        break;
                    case Key.F:
                        EntitySearchBox?.Focus();
                        EntitySearchBox?.SelectAll();
                        e.Handled = true;
                        break;
                    case Key.D1:
                        if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 0;
                        e.Handled = true;
                        break;
                    case Key.D2:
                        if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 1;
                        e.Handled = true;
                        break;
                    case Key.D3:
                        if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 2;
                        e.Handled = true;
                        break;
                }
            }
        }

        public void OpenCommandPalette()
        {
            var vm = DataContext as ExplorerViewModel;
            if (vm == null)
                return;

            var commands = BuildPaletteCommands(vm);
            var palette = new WindowCommandPalette(commands)
            {
                Owner = this
            };
            palette.ShowDialog();
        }

        private List<PaletteCommandEntry> BuildPaletteCommands(ExplorerViewModel vm)
        {
            return new List<PaletteCommandEntry>
            {
                // File
                new PaletteCommandEntry { Category = "File", Name = "Open World...", Shortcut = "Ctrl+O", Command = vm.OpenCommand },
                new PaletteCommandEntry { Category = "File", Name = "Save World", Shortcut = "Ctrl+S", Command = vm.SaveCommand },
                new PaletteCommandEntry { Category = "File", Name = "Reload World", Shortcut = "Ctrl+R", Command = vm.ReloadCommand },
                new PaletteCommandEntry { Category = "Edit", Name = "Undo", Shortcut = "Ctrl+Z", Command = vm.UndoCommand },
                new PaletteCommandEntry { Category = "Edit", Name = "Redo", Shortcut = "Ctrl+Y", Command = vm.RedoCommand },

                // Navigation
                new PaletteCommandEntry { Category = "View", Name = "Focus Entity Search", Shortcut = "Ctrl+F", DirectAction = () => { EntitySearchBox?.Focus(); EntitySearchBox?.SelectAll(); } },
                new PaletteCommandEntry { Category = "View", Name = "Switch to Inspector Tab", Shortcut = "Ctrl+1", DirectAction = () => { if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 0; } },
                new PaletteCommandEntry { Category = "View", Name = "Switch to 3D Preview Tab", Shortcut = "Ctrl+2", DirectAction = () => { if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 1; } },
                new PaletteCommandEntry { Category = "View", Name = "Switch to Customizer Tab", Shortcut = "Ctrl+3", DirectAction = () => { if (WorkspaceTabs != null) WorkspaceTabs.SelectedIndex = 2; } },
                new PaletteCommandEntry { Category = "View", Name = "Open Standalone 3D Window", Command = vm.Preview3DCommand },

                // Filter Pills
                new PaletteCommandEntry { Category = "Filter", Name = "Show All Entities", Command = vm.SetEntityFilterCommand, Parameter = "All" },
                new PaletteCommandEntry { Category = "Filter", Name = "Show Grids Only", Command = vm.SetEntityFilterCommand, Parameter = "Grids" },
                new PaletteCommandEntry { Category = "Filter", Name = "Show Planets Only", Command = vm.SetEntityFilterCommand, Parameter = "Planets" },
                new PaletteCommandEntry { Category = "Filter", Name = "Show Voxels Only", Command = vm.SetEntityFilterCommand, Parameter = "Voxels" },
                new PaletteCommandEntry { Category = "Filter", Name = "Show Players Only", Command = vm.SetEntityFilterCommand, Parameter = "Players" },

                // Import / Export / Create
                new PaletteCommandEntry { Category = "Import", Name = "Blueprint Library Browser...", Shortcut = "Ctrl+B", Command = vm.BlueprintBrowserCommand },
                new PaletteCommandEntry { Category = "Import", Name = "Import Sandbox Object...", Command = vm.ImportSandboxObjectCommand },
                new PaletteCommandEntry { Category = "Import", Name = "Import Voxel / Asteroid...", Command = vm.ImportVoxelCommand },
                new PaletteCommandEntry { Category = "Import", Name = "Import 3D Asteroid...", Command = vm.ImportAsteroidModelCommand },
                new PaletteCommandEntry { Category = "Import", Name = "Import 3D Model...", Command = vm.ImportModelCommand },
                new PaletteCommandEntry { Category = "Import", Name = "Import Image...", Command = vm.ImportImageCommand },
                new PaletteCommandEntry { Category = "Export", Name = "Export Blueprint...", Command = vm.ExportBlueprintCommand },
                new PaletteCommandEntry { Category = "Export", Name = "Export Prefab...", Command = vm.ExportPrefabObjectCommand },
                new PaletteCommandEntry { Category = "Export", Name = "Export Spawn Group...", Command = vm.ExportSpawnGroupObjectCommand },
                new PaletteCommandEntry { Category = "Export", Name = "Export Sandbox (With Owner)...", Command = vm.ExportSandboxObjectCommand },
                new PaletteCommandEntry { Category = "Export", Name = "Export Sandbox (No Owner)...", Command = vm.ExportBasicSandboxObjectCommand },
                new PaletteCommandEntry { Category = "Create", Name = "Create Floating Component...", Command = vm.CreateFloatingItemCommand },
                new PaletteCommandEntry { Category = "Create", Name = "Create Asteroid Field...", Command = vm.GenerateVoxelFieldCommand },

                // Selection & Grid Operations
                new PaletteCommandEntry { Category = "Selection", Name = "Delete Selected", Shortcut = "Del", Command = vm.DeleteObjectCommand },
                new PaletteCommandEntry { Category = "Selection", Name = "Copy GPS to Clipboard", Shortcut = "Ctrl+G", Command = vm.CopyObjectGpsCommand },
                new PaletteCommandEntry { Category = "Selection", Name = "Group Move...", Shortcut = "Ctrl+M", Command = vm.GroupMoveCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Repair Selected Ships", Shortcut = "Ctrl+Shift+R", Command = vm.RepairShipsCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Snap Above Nearest Planet (+150m)", Shortcut = "Ctrl+Shift+P", Command = vm.SnapToPlanetCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Reset Velocity (Stop)", Command = vm.ResetVelocityCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Convert to Ship", Command = vm.ConvertToShipCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Convert to Station", Command = vm.ConvertToStationCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Enable Inertia Tensor", Command = vm.InertiaTensorOnCommand, Parameter = true },
                new PaletteCommandEntry { Category = "Grid", Name = "Rejoin Ship Parts", Command = vm.RejoinShipCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Merge Ship Parts", Command = vm.JoinShipPartsCommand },
                new PaletteCommandEntry { Category = "Grid", Name = "Select Joined Grids (Mechanical)", Command = vm.SelectJoinedGridsCommand, Parameter = GridConnectionType.Mechanical },
                new PaletteCommandEntry { Category = "Grid", Name = "Select Joined Grids (Connector)", Command = vm.SelectJoinedGridsCommand, Parameter = GridConnectionType.ConnectorLock },
                new PaletteCommandEntry { Category = "Grid", Name = "Select Joined Grids (Mechanical + Connector)", Command = vm.SelectJoinedGridsCommand, Parameter = GridConnectionType.ConnectorLock_Mechanical },
                new PaletteCommandEntry { Category = "Grid", Name = "Grid Customizer (Skins / Scripts / PCU)...", Shortcut = "Ctrl+Shift+C", Command = vm.GridCustomizerCommand },
                new PaletteCommandEntry { Category = "Voxel", Name = "Merge Selected Asteroids...", Command = vm.VoxelMergeCommand },

                // World & Tools
                new PaletteCommandEntry { Category = "World", Name = "Mod & DLC Audit...", Shortcut = "Ctrl+Shift+A", Command = vm.AnalyzeDependenciesCommand },
                new PaletteCommandEntry { Category = "World", Name = "Trash Cleaner...", Shortcut = "Ctrl+Shift+T", Command = vm.TrashCleanerCommand },
                new PaletteCommandEntry { Category = "World", Name = "World Resource Report...", Command = vm.WorldReportCommand },
                new PaletteCommandEntry { Category = "World", Name = "World Component List...", Command = vm.OpenComponentListCommand },
                new PaletteCommandEntry { Category = "World", Name = "Open World Folder", Command = vm.OpenFolderCommand },
                new PaletteCommandEntry { Category = "World", Name = "View Raw Sandbox", Command = vm.ViewSandboxCommand },
                new PaletteCommandEntry { Category = "World", Name = "View Steam Workshop", Command = vm.OpenWorkshopCommand },

                // Options
                new PaletteCommandEntry { Category = "Options", Name = "Settings...", Shortcut = "Ctrl+,", Command = vm.OpenSettingsCommand },
                new PaletteCommandEntry { Category = "Options", Name = "About SEToolbox Next...", Shortcut = "F1", Command = vm.AboutCommand }
            };
        }
    }
}
