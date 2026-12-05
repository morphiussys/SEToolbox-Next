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

        private async void ImportImage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
                if (dlg.ShowDialog() != true) return;

                if (!int.TryParse(ImageMaxSizeBox.Text, out int maxDim)) maxDim = 48;
                bool large = ImageLargeGridChk.IsChecked == true;
                bool heavy = ImageHeavyArmorChk.IsChecked == true;

                StatusText.Text = "Converting image to CubeGrid...";
                int blocks = await _vm.Session.ImportImageAsGridAsync(dlg.FileName, maxDim, large, heavy);
                _vm.NotifyWorldMutated($"Imported image grid ({blocks:#,##0} blocks).");
                StatusText.Text = $"Imported image grid ({blocks:#,##0} blocks).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Image import failed: {ex.Message}";
            }
        }

        private async void Import3DModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog { Filter = "3D Models (*.obj;*.stl)|*.obj;*.stl" };
                if (dlg.ShowDialog() != true) return;

                if (!int.TryParse(ModelMaxSizeBox.Text, out int maxDim)) maxDim = 32;
                bool large = ModelLargeGridChk.IsChecked == true;
                bool heavy = ModelHeavyArmorChk.IsChecked == true;

                StatusText.Text = "Voxelizing 3D model into CubeGrid...";
                int blocks = await _vm.Session.Import3DModelAsGridAsync(dlg.FileName, maxDim, large, heavy);
                _vm.NotifyWorldMutated($"Imported 3D model grid ({blocks:#,##0} blocks).");
                StatusText.Text = $"Imported 3D model grid ({blocks:#,##0} blocks).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"3D import failed: {ex.Message}";
            }
        }

        private void ImportVoxel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog { Filter = "Space Engineers Voxel (*.vx2)|*.vx2" };
                if (dlg.ShowDialog() != true) return;

                string storageName = _vm.Session.ImportVoxelFile(dlg.FileName);
                _vm.NotifyWorldMutated($"Imported asteroid voxel '{storageName}'.");
                StatusText.Text = $"Imported asteroid voxel '{storageName}'.";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Voxel import failed: {ex.Message}";
            }
        }

        private async void Import3DAsteroid_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog { Filter = "3D Models (*.obj;*.stl)|*.obj;*.stl" };
                if (dlg.ShowDialog() != true) return;

                if (!int.TryParse(ModelMaxSizeBox.Text, out int maxDim)) maxDim = 32;
                StatusText.Text = "Converting 3D model to .vx2 asteroid...";
                string storageName = await _vm.Session.Import3DModelAsVoxelAsync(dlg.FileName, maxDim);
                _vm.NotifyWorldMutated($"Imported 3D asteroid '{storageName}'.");
                StatusText.Text = $"Imported 3D asteroid '{storageName}'.";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"3D asteroid import failed: {ex.Message}";
            }
        }

        private async void GenerateField_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!int.TryParse(FieldCountBox.Text, out int count)) count = 5;
                if (!double.TryParse(FieldRadiusBox.Text, out double radius)) radius = 18;
                if (!double.TryParse(FieldDistBox.Text, out double dist)) dist = 350;

                StatusText.Text = $"Generating {count} procedural asteroid(s)...";
                int created = await _vm.Session.GenerateAsteroidFieldAsync(count, Math.Max(8, radius * 0.7), radius * 1.3, Math.Max(100, dist * 0.6), dist * 1.4);
                _vm.NotifyWorldMutated($"Generated {created} procedural asteroid(s).");
                StatusText.Text = $"Generated {created} procedural asteroid(s).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Asteroid field generation failed: {ex.Message}";
            }
        }
    }
}
