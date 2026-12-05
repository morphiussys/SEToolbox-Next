namespace SEToolbox.ViewModels
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Windows.Input;
    using SEToolbox.Services;
    using SEToolbox.Support;
    using VRage.Game;
    using VRageMath;

    public sealed class BlueprintBrowserViewModel : BaseViewModel
    {
        private readonly List<BlueprintEntry> _all = new List<BlueprintEntry>();
        private string _searchText = string.Empty;
        private string _targetGpsText = "GPS:Spawn:0:0:0:#FF75C9F1:";
        private BlueprintEntry _selectedBlueprint;
        private string _statusText;
        private bool? _closeResult;

        public BlueprintBrowserViewModel(BaseViewModel parentViewModel, string blueprintsRoot)
            : base(parentViewModel)
        {
            Blueprints = new ObservableCollection<BlueprintEntry>();
            _statusText = $"Scanning blueprints in '{blueprintsRoot}'...";
            System.Threading.Tasks.Task.Run(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var scanned = BlueprintLibraryService.ScanBlueprints(blueprintsRoot);
                sw.Stop();
                var disp = System.Windows.Application.Current?.Dispatcher;
                void apply()
                {
                    _all.Clear();
                    _all.AddRange(scanned);
                    ApplyFilter();
                    StatusText = $"Found {_all.Count} blueprint(s) in {sw.ElapsedMilliseconds} ms.";
                }
                if (disp != null)
                    disp.BeginInvoke((System.Action)apply);
                else
                    apply();
            });
        }

        public ObservableCollection<BlueprintEntry> Blueprints { get; }
        public List<MyObjectBuilder_CubeGrid> ImportedGrids { get; } = new List<MyObjectBuilder_CubeGrid>();

        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value ?? string.Empty;
                OnPropertyChanged(nameof(SearchText));
                ApplyFilter();
            }
        }

        public string TargetGpsText
        {
            get => _targetGpsText;
            set { _targetGpsText = value; OnPropertyChanged(nameof(TargetGpsText)); }
        }

        public BlueprintEntry SelectedBlueprint
        {
            get => _selectedBlueprint;
            set
            {
                _selectedBlueprint = value;
                OnPropertyChanged(nameof(SelectedBlueprint));
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool? CloseResult
        {
            get => _closeResult;
            set { _closeResult = value; OnPropertyChanged(nameof(CloseResult)); }
        }

        public string StatusText
        {
            get => _statusText;
            private set { _statusText = value; OnPropertyChanged(nameof(StatusText)); }
        }

        public ICommand ImportCommand => new DelegateCommand(ImportExecuted, () => _selectedBlueprint != null);

        private void ApplyFilter()
        {
            Blueprints.Clear();
            foreach (var bp in _all)
            {
                if (string.IsNullOrWhiteSpace(_searchText) ||
                    (bp.Name != null && bp.Name.IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    Blueprints.Add(bp);
                }
            }
            SelectedBlueprint = Blueprints.FirstOrDefault();
        }

        private void ImportExecuted()
        {
            if (_selectedBlueprint == null)
                return;

            var pos = GpsCoordinate.TryParse(_targetGpsText, out var gps) ? gps.Position : Vector3D.Zero;
            var grids = BlueprintLibraryService.CloneGridsAtPosition(_selectedBlueprint.FilePath, pos);
            ImportedGrids.AddRange(grids);
            StatusText = $"Staged {grids.Count} grid(s) from '{_selectedBlueprint.Name}' at {pos.X:0.#}, {pos.Y:0.#}, {pos.Z:0.#}.";
            if (grids.Count > 0)
                CloseResult = true;
        }
    }
}
