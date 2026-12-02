namespace SEToolbox.ViewModels
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Windows.Input;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Services;
    using VRage.Game;

    public sealed class DependencyReportViewModel : BaseViewModel
    {
        private readonly IList<MyObjectBuilder_CubeGrid> _grids;
        private string _summaryText;
        private bool _modified;

        public DependencyReportViewModel(BaseViewModel parentViewModel, IEnumerable<MyObjectBuilder_CubeGrid> grids)
            : base(parentViewModel)
        {
            _grids = (grids ?? Enumerable.Empty<MyObjectBuilder_CubeGrid>()).ToList();
            Entries = new ObservableCollection<DependencyEntry>();
            Refresh();
        }

        public ObservableCollection<DependencyEntry> Entries { get; }

        public string SummaryText
        {
            get => _summaryText;
            private set
            {
                _summaryText = value;
                OnPropertyChanged(nameof(SummaryText));
            }
        }

        public bool WasModified => _modified;

        public ICommand StripMissingCommand => new DelegateCommand(StripMissingExecuted, () => Entries.Any(e => e.Category == "Missing"));
        public ICommand VanillaArmorCommand => new DelegateCommand(VanillaArmorExecuted, () => _grids.Count > 0);
        public ICommand RefreshCommand => new DelegateCommand(Refresh);

        private void Refresh()
        {
            Entries.Clear();
            var report = DependencyAnalyzer.Analyze(_grids);
            foreach (var entry in report.Entries)
                Entries.Add(entry);

            SummaryText = $"Scanned {report.TotalGridsScanned} grids ({report.TotalBlocksScanned:N0} blocks) — " +
                          $"DLC: {report.DlcBlockCount:N0} | Mod: {report.ModBlockCount:N0} | Missing: {report.MissingBlockCount:N0}";
        }

        private void StripMissingExecuted()
        {
            if (DependencyAnalyzer.StripMissingBlocks(_grids) > 0)
            {
                _modified = true;
                Refresh();
            }
        }

        private void VanillaArmorExecuted()
        {
            if (DependencyAnalyzer.ClearDlcSkinsAndDowngradeArmor(_grids) > 0)
            {
                _modified = true;
                Refresh();
            }
        }
    }
}
