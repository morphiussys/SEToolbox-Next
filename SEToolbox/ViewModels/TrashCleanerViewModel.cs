namespace SEToolbox.ViewModels
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Windows.Input;
    using SEToolbox.Services;
    using VRage.ObjectBuilders;
    using VRageMath;

    public sealed class TrashCleanerViewModel : BaseViewModel
    {
        private readonly IList<MyObjectBuilder_EntityBase> _entities;
        private readonly IList<Vector3D> _playerPositions;
        private int _minBlockCount = 15;
        private bool _requirePowerOrBeacon = true;
        private bool _removeFloatingObjects = true;
        private string _maxDistanceKmText = string.Empty;
        private string _statusText;
        private int _removedCount;

        public TrashCleanerViewModel(
            BaseViewModel parentViewModel,
            IList<MyObjectBuilder_EntityBase> entities,
            IList<Vector3D> playerPositions)
            : base(parentViewModel)
        {
            _entities = entities;
            _playerPositions = playerPositions;
            Candidates = new ObservableCollection<TrashCandidate>();
            Scan();
        }

        public ObservableCollection<TrashCandidate> Candidates { get; }

        public int MinBlockCount
        {
            get => _minBlockCount;
            set { _minBlockCount = value; OnPropertyChanged(nameof(MinBlockCount)); }
        }

        public bool RequirePowerOrBeacon
        {
            get => _requirePowerOrBeacon;
            set { _requirePowerOrBeacon = value; OnPropertyChanged(nameof(RequirePowerOrBeacon)); }
        }

        public bool RemoveFloatingObjects
        {
            get => _removeFloatingObjects;
            set { _removeFloatingObjects = value; OnPropertyChanged(nameof(RemoveFloatingObjects)); }
        }

        public string MaxDistanceKmText
        {
            get => _maxDistanceKmText;
            set { _maxDistanceKmText = value; OnPropertyChanged(nameof(MaxDistanceKmText)); }
        }

        public string StatusText
        {
            get => _statusText;
            private set { _statusText = value; OnPropertyChanged(nameof(StatusText)); }
        }

        public int RemovedCount => _removedCount;

        public ICommand ScanCommand => new DelegateCommand(Scan);
        public ICommand PurgeCommand => new DelegateCommand(Purge, () => Candidates.Any(c => c.Selected));

        private void Scan()
        {
            Candidates.Clear();
            double? maxKm = double.TryParse(_maxDistanceKmText, out double parsed) && parsed > 0 ? parsed : (double?)null;
            var rules = new TrashCleanRules
            {
                MinBlockCount = _minBlockCount,
                RequirePowerOrBeacon = _requirePowerOrBeacon,
                RemoveFloatingObjects = _removeFloatingObjects,
                MaxDistanceFromPlayersKm = maxKm,
            };

            foreach (var c in WorldCleanerService.FindCandidates(_entities, _playerPositions, rules))
                Candidates.Add(c);

            StatusText = $"Found {Candidates.Count} matching candidate(s).";
        }

        private void Purge()
        {
            int count = WorldCleanerService.ApplyCleanup(_entities, Candidates);
            _removedCount += count;
            Scan();
            StatusText = $"Purged {count} entity(ies).";
        }
    }
}
