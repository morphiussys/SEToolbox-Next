namespace SEToolbox.ViewModels
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Windows.Input;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Services;
    using VRage.Game;

    public sealed class GridCustomizerViewModel : BaseViewModel
    {
        private readonly IList<MyObjectBuilder_CubeGrid> _grids;
        private string _selectedSkin = "Clean_Armor";
        private string _customDataFilter = string.Empty;
        private PbScriptEntry _selectedPb;
        private CustomDataEntry _selectedCustomData;
        private string _statusText;
        private bool _modified;

        public GridCustomizerViewModel(BaseViewModel parentViewModel, IEnumerable<MyObjectBuilder_CubeGrid> grids)
            : base(parentViewModel)
        {
            _grids = (grids ?? Enumerable.Empty<MyObjectBuilder_CubeGrid>()).ToList();
            AvailableSkins = GridCustomizerService.CommonArmorSkins;
            PbScripts = new ObservableCollection<PbScriptEntry>(GridCustomizerService.ExtractProgrammableBlocks(_grids));
            CustomDataItems = new ObservableCollection<CustomDataEntry>(GridCustomizerService.FindCustomDataBlocks(_grids));
            OwnerPcus = new ObservableCollection<OwnerPcuSummary>(GridCustomizerService.ComputePcuByOwner(_grids));
            _selectedPb = PbScripts.FirstOrDefault();
            _selectedCustomData = CustomDataItems.FirstOrDefault();
            _statusText = $"Loaded {_grids.Count} grid(s): {PbScripts.Count} PB script(s), {CustomDataItems.Count} CustomData block(s).";
        }

        public string[] AvailableSkins { get; }
        public ObservableCollection<PbScriptEntry> PbScripts { get; }
        public ObservableCollection<CustomDataEntry> CustomDataItems { get; }
        public ObservableCollection<OwnerPcuSummary> OwnerPcus { get; }

        public bool WasModified => _modified;

        public string SelectedSkin
        {
            get => _selectedSkin;
            set { _selectedSkin = value; OnPropertyChanged(nameof(SelectedSkin)); }
        }

        public string CustomDataFilter
        {
            get => _customDataFilter;
            set { _customDataFilter = value; OnPropertyChanged(nameof(CustomDataFilter)); }
        }

        public PbScriptEntry SelectedPb
        {
            get => _selectedPb;
            set { _selectedPb = value; OnPropertyChanged(nameof(SelectedPb)); }
        }

        public CustomDataEntry SelectedCustomData
        {
            get => _selectedCustomData;
            set { _selectedCustomData = value; OnPropertyChanged(nameof(SelectedCustomData)); }
        }

        public string StatusText
        {
            get => _statusText;
            private set { _statusText = value; OnPropertyChanged(nameof(StatusText)); }
        }

        public ICommand ApplySkinCommand => new DelegateCommand(() =>
        {
            int count = GridCustomizerService.ApplyArmorSkin(_grids, _selectedSkin);
            if (count > 0) _modified = true;
            StatusText = $"Updated SkinSubtypeId on {count} block(s).";
        });

        public ICommand SavePbScriptCommand => new DelegateCommand(() =>
        {
            if (_selectedPb != null && GridCustomizerService.UpdateProgrammableBlockScript(_selectedPb, _selectedPb.Program))
            {
                _modified = true;
                StatusText = $"Saved script on '{_selectedPb.BlockName}'.";
            }
        }, () => _selectedPb != null);

        public ICommand FilterCustomDataCommand => new DelegateCommand(() =>
        {
            CustomDataItems.Clear();
            foreach (var item in GridCustomizerService.FindCustomDataBlocks(_grids, _customDataFilter))
                CustomDataItems.Add(item);
            SelectedCustomData = CustomDataItems.FirstOrDefault();
        });

        public ICommand SaveCustomDataCommand => new DelegateCommand(() =>
        {
            if (_selectedCustomData?.Block != null)
            {
                _selectedCustomData.Block.PublicDescription = _selectedCustomData.CustomData ?? string.Empty;
                _modified = true;
                StatusText = $"Saved LCD text on '{_selectedCustomData.BlockName}'.";
            }
        }, () => _selectedCustomData != null);
    }
}
