using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using SEToolbox.Services;
using SEToolbox.Studio.ViewModels;
using Wpf.Ui.Controls;

namespace SEToolbox.Studio
{
    public partial class DiagnosticsWindow : FluentWindow
    {
        private readonly StudioViewModel _vm;
        private List<TrashCandidate> _trashCandidates = new List<TrashCandidate>();

        public DiagnosticsWindow(StudioViewModel viewModel)
        {
            InitializeComponent();
            _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            WorldHeaderText.Text = _vm.Session.ActiveWorld != null
                ? $"{_vm.Session.ActiveWorld.Name} ({_vm.Session.ActiveWorld.GameMode})"
                : "No world loaded";
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            var dir = _vm.Session.ActiveWorld?.DirectoryPath;
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                Process.Start("explorer.exe", dir);
        }

        private void ViewRawSandbox_Click(object sender, RoutedEventArgs e)
        {
            var sbc = _vm.Session.ActiveWorld?.SandboxPath;
            if (!string.IsNullOrEmpty(sbc) && File.Exists(sbc))
                Process.Start("notepad.exe", sbc);
        }

        private async void ScanTrash_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int.TryParse(MinBlocksBox.Text, out int minBlocks);
                double? distKm = double.TryParse(DistKmBox.Text, out double d) ? d : (double?)null;
                var rules = new TrashCleanRules
                {
                    MinBlockCount = Math.Max(0, minBlocks),
                    RequirePowerOrBeacon = RequirePowerChk.IsChecked == true,
                    RemoveFloatingObjects = IncludeFloatingChk.IsChecked == true,
                    MaxDistanceFromPlayersKm = distKm
                };

                StatusText.Text = "Scanning for trash candidates...";
                _trashCandidates = await _vm.Session.FindTrashCandidatesAsync(rules);
                TrashList.ItemsSource = _trashCandidates;
                StatusText.Text = $"Found {_trashCandidates.Count:#,##0} trash candidate(s).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Trash scan error: {ex.Message}";
            }
        }

        private void ApplyTrash_Click(object sender, RoutedEventArgs e)
        {
            var selected = _trashCandidates.Where(c => c.Selected).ToList();
            if (selected.Count == 0)
            {
                StatusText.Text = "No trash candidates selected.";
                return;
            }

            int removed = _vm.Session.ApplyTrashCleanup(selected);
            _trashCandidates = _trashCandidates.Where(c => !c.Selected).ToList();
            TrashList.ItemsSource = _trashCandidates;
            _vm.NotifyWorldMutated($"Trash Cleaner removed {removed:#,##0} entity(s).");
            StatusText.Text = $"Removed {removed:#,##0} entity(s). Remember to Save World.";
        }

        private async void ScanDeps_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                StatusText.Text = "Scanning grids for Mod, DLC, and Missing definitions...";
                var report = await _vm.Session.AuditDependenciesAsync();
                DepsList.ItemsSource = report.Entries;
                AuditSummaryText.Text = $"Grids: {report.TotalGridsScanned} | Blocks: {report.TotalBlocksScanned:#,##0} | Missing: {report.MissingBlockCount:#,##0} | DLC: {report.DlcBlockCount:#,##0} | Mod: {report.ModBlockCount:#,##0}";
                StatusText.Text = $"Dependency audit complete ({report.Entries.Count} unique entries).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Dependency scan error: {ex.Message}";
            }
        }

        private void DowngradeDlc_Click(object sender, RoutedEventArgs e)
        {
            int changed = _vm.Session.ClearDlcSkinsAndDowngradeArmor();
            _vm.NotifyWorldMutated($"Cleared DLC skins / downgraded {changed:#,##0} block(s).");
            StatusText.Text = $"Updated {changed:#,##0} DLC skin/armor block(s).";
        }

        private void StripMissing_Click(object sender, RoutedEventArgs e)
        {
            int removed = _vm.Session.StripMissingBlocks();
            _vm.NotifyWorldMutated($"Stripped {removed:#,##0} missing block(s).");
            StatusText.Text = $"Stripped {removed:#,##0} missing block(s).";
        }

        private async void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                StatusText.Text = "Generating world resource & component report...";
                var report = await _vm.Session.BuildResourceReportAsync();
                ReportList.ItemsSource = report.Components;
                ReportSummaryText.Text = $"Entities: {report.TotalEntities:#,##0} | Grids: {report.GridCount:#,##0} | Planets: {report.PlanetCount} | Voxels: {report.VoxelCount} | Blocks: {report.TotalBlocks:#,##0} | PCU: {report.TotalPcu:#,##0} | Damaged: {report.DamagedBlocks:#,##0} | Est. Build Time: {report.FormattedBuildTime}";
                StatusText.Text = $"Report generated ({report.Components.Count:#,##0} unique block types).";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Report error: {ex.Message}";
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
