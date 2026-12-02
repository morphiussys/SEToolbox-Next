using System;
using System.Windows;
using Microsoft.Win32;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public partial class ImportExportWindow : FluentWindow
    {
        private readonly StudioViewModel _vm;

        public ImportExportWindow(StudioViewModel viewModel)
        {
            InitializeComponent();
            _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));

            if (_vm.SelectedEntity != null)
            {
                ExportTargetText.Text = $"Selected: {_vm.SelectedEntity.DisplayName} ({_vm.SelectedEntity.KindLabel})";
                BlueprintNameBox.Text = _vm.SelectedEntity.DisplayName;
            }
            else
            {
                ExportTargetText.Text = "Selected: None (select an entity to export)";
            }
        }

        private void ExportBlueprint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_vm.SelectedEntity == null) throw new InvalidOperationException("Select a CubeGrid first.");
                string path = _vm.Session.ExportBlueprint(_vm.SelectedEntity.EntityId, BlueprintNameBox.Text);
                StatusText.Text = $"Exported Blueprint to: {path}";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Export failed: {ex.Message}";
            }
        }

        private void ExportPrefab_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_vm.SelectedEntity == null) throw new InvalidOperationException("Select a CubeGrid first.");
                var dlg = new SaveFileDialog { Filter = "Prefab (*.sbc)|*.sbc", FileName = $"{_vm.SelectedEntity.DisplayName}.sbc" };
                if (dlg.ShowDialog() == true)
                {
                    _vm.Session.ExportPrefab(_vm.SelectedEntity.EntityId, dlg.FileName, StripOwnerChk.IsChecked == true);
                    StatusText.Text = $"Exported Prefab: {dlg.FileName}";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Export failed: {ex.Message}";
            }
        }

        private void ExportSpawnGroup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_vm.SelectedEntity == null) throw new InvalidOperationException("Select a CubeGrid first.");
                var dlg = new SaveFileDialog { Filter = "Spawn Group (*.sbc)|*.sbc", FileName = $"{_vm.SelectedEntity.DisplayName}_SpawnGroup.sbc" };
                if (dlg.ShowDialog() == true)
                {
                    _vm.Session.ExportSpawnGroup(_vm.SelectedEntity.EntityId, dlg.FileName, StripOwnerChk.IsChecked == true);
                    StatusText.Text = $"Exported Spawn Group: {dlg.FileName}";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Export failed: {ex.Message}";
            }
        }

        private void ExportSandbox_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_vm.SelectedEntity == null) throw new InvalidOperationException("Select an entity first.");
                var dlg = new SaveFileDialog { Filter = "Sandbox Object (*.sbc)|*.sbc", FileName = $"{_vm.SelectedEntity.DisplayName}.sbc" };
                if (dlg.ShowDialog() == true)
                {
                    _vm.Session.ExportSandboxObject(_vm.SelectedEntity.EntityId, dlg.FileName, StripOwnerChk.IsChecked == true);
                    StatusText.Text = $"Exported Sandbox Object: {dlg.FileName}";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Export failed: {ex.Message}";
            }
        }

        private void ImportFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog { Filter = "Space Engineers (*.sbc;*.sbcB5)|*.sbc;*.sbcB5|All Files (*.*)|*.*" };
                if (dlg.ShowDialog() == true)
                {
                    int added = _vm.Session.ImportSandboxFile(dlg.FileName);
                    if (added > 0)
                    {
                        _vm.NotifyWorldMutated($"Imported {added} entity(s) from {System.IO.Path.GetFileName(dlg.FileName)}.");
                        StatusText.Text = $"Imported {added} entity(s).";
                    }
                    else
                    {
                        StatusText.Text = "No compatible entities found in file.";
                    }
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Import failed: {ex.Message}";
            }
        }

        private void CreateFloating_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string cat = (ItemCategoryBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "Component";
                string subtype = ItemSubtypeBox.Text;
                if (!decimal.TryParse(ItemAmountBox.Text, out decimal amount) || amount <= 0)
                    amount = 1;

                _vm.Session.CreateFloatingObject(cat, subtype, amount);
                _vm.NotifyWorldMutated($"Created {subtype} x{amount} near player.");
                StatusText.Text = $"Spawned {subtype} x{amount} near player.";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Create failed: {ex.Message}";
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
