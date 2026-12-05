using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SEToolbox.Core.Kernel;
using SEToolbox.Services;

namespace SEToolbox.Studio.ViewModels
{
    public sealed class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;

        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public bool CanExecute(object parameter) => _canExecute == null || _canExecute(parameter);
        public void Execute(object parameter) => _execute(parameter);
        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
    }

    public sealed class StudioViewModel : INotifyPropertyChanged
    {
        private readonly SeKernelSession _session = new SeKernelSession();
        public SeKernelSession Session => _session;
        public void NotifyWorldMutated(string status) => RefreshAfterEdit(status);
        private CancellationTokenSource _selectionCts;

        private List<EntitySummary> _allEntities = new List<EntitySummary>();
        private List<CubeSummary> _allCubes = new List<CubeSummary>();
        private List<BlueprintEntry> _allBlueprints = new List<BlueprintEntry>();
        private List<EntitySummary> _selectedEntities = new List<EntitySummary>();

        public ObservableCollection<WorldInfo> Worlds { get; } = new ObservableCollection<WorldInfo>();
        public ObservableCollection<EntitySummary> FilteredEntities { get; } = new ObservableCollection<EntitySummary>();
        public ObservableCollection<CubeSummary> FilteredCubes { get; } = new ObservableCollection<CubeSummary>();
        public ObservableCollection<BlueprintEntry> FilteredBlueprints { get; } = new ObservableCollection<BlueprintEntry>();
        public ObservableCollection<PbScriptEntry> PbScripts { get; } = new ObservableCollection<PbScriptEntry>();
        public ObservableCollection<CustomDataEntry> CustomDataItems { get; } = new ObservableCollection<CustomDataEntry>();
        public ObservableCollection<OwnerPcuSummary> OwnerPcus { get; } = new ObservableCollection<OwnerPcuSummary>();
        public ObservableCollection<PlayerIdentitySummary> WorldPlayers { get; } = new ObservableCollection<PlayerIdentitySummary>();
        public ObservableCollection<string> AvailableCubeSubtypes { get; } = new ObservableCollection<string>();
        public ObservableCollection<InventoryItemSummary> CubeInventory { get; } = new ObservableCollection<InventoryItemSummary>();
        public ObservableCollection<WorldComponentSummary> GridConstruction { get; } = new ObservableCollection<WorldComponentSummary>();
        public string[] AvailableSkins => GridCustomizerService.CommonArmorSkins;

        private WorldInfo _selectedWorld;
        public WorldInfo SelectedWorld
        {
            get => _selectedWorld;
            set { _selectedWorld = value; OnPropertyChanged(); }
        }

        private EntitySummary _selectedEntity;
        public EntitySummary SelectedEntity
        {
            get => _selectedEntity;
            set
            {
                if (_selectedEntity != value)
                {
                    _selectedEntity = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(HasSelection));
                    OnPropertyChanged(nameof(IsGridSelected));
                    OnPropertyChanged(nameof(IsPlanetSelected));
                    OnPropertyChanged(nameof(IsVoxelSelected));
                    OnPropertyChanged(nameof(IsCharacterSelected));
                    OnPropertyChanged(nameof(IsFloatingSelected));
                    OnPropertyChanged(nameof(IsMeteorSelected));
                    SelectedDetail = value != null ? _session.GetEntityDetail(value.EntityId) : null;
                    _ = LoadSelectedEntityDetailsAsync(value);
                }
            }
        }

        private GridInspection _currentInspection;
        public GridInspection CurrentInspection
        {
            get => _currentInspection;
            set { _currentInspection = value; OnPropertyChanged(); }
        }

        private EntityDetail _selectedDetail;
        public EntityDetail SelectedDetail
        {
            get => _selectedDetail;
            set { _selectedDetail = value; OnPropertyChanged(); }
        }

        private string _pasteGpsInput = string.Empty;
        public string PasteGpsInput
        {
            get => _pasteGpsInput;
            set { _pasteGpsInput = value ?? string.Empty; OnPropertyChanged(); }
        }

        private Model3DGroup _previewModel;
        public Model3DGroup PreviewModel
        {
            get => _previewModel;
            set { _previewModel = value; OnPropertyChanged(); }
        }

        private Point3DCollection _previewWireframe;
        public Point3DCollection PreviewWireframe
        {
            get => _previewWireframe;
            set { _previewWireframe = value; OnPropertyChanged(); }
        }

        private string _searchQuery = string.Empty;
        public string SearchQuery
        {
            get => _searchQuery;
            set { _searchQuery = value ?? string.Empty; OnPropertyChanged(); ApplyEntityFilter(); }
        }

        public string[] KindFilters { get; } = { "All", "Grids", "Planets", "Voxels", "Players" };

        private string _kindFilter = "All";
        public string KindFilter
        {
            get => _kindFilter;
            set { _kindFilter = value ?? "All"; OnPropertyChanged(); ApplyEntityFilter(); }
        }

        private string _cubeFilter = string.Empty;
        public string CubeFilter
        {
            get => _cubeFilter;
            set { _cubeFilter = value ?? string.Empty; OnPropertyChanged(); ApplyCubeFilter(); }
        }

        private string _blueprintFilter = string.Empty;
        public string BlueprintFilter
        {
            get => _blueprintFilter;
            set { _blueprintFilter = value ?? string.Empty; OnPropertyChanged(); ApplyBlueprintFilter(); }
        }

        private BlueprintEntry _selectedBlueprint;
        public BlueprintEntry SelectedBlueprint
        {
            get => _selectedBlueprint;
            set { _selectedBlueprint = value; OnPropertyChanged(); }
        }

        private CubeSummary _selectedCube;
        public CubeSummary SelectedCube
        {
            get => _selectedCube;
            set { _selectedCube = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasSelectedCube)); RefreshCubeInventory(); }
        }
        public bool HasSelectedCube => SelectedCube != null;

        private PlayerIdentitySummary _selectedPlayer;
        public PlayerIdentitySummary SelectedPlayer { get => _selectedPlayer; set { _selectedPlayer = value; OnPropertyChanged(); } }

        private string _replaceToSubtype = string.Empty;
        public string ReplaceToSubtype { get => _replaceToSubtype; set { _replaceToSubtype = value ?? string.Empty; OnPropertyChanged(); } }

        private byte _cubeColorR = 180;
        public byte CubeColorR { get => _cubeColorR; set { _cubeColorR = value; OnPropertyChanged(); } }
        private byte _cubeColorG = 180;
        public byte CubeColorG { get => _cubeColorG; set { _cubeColorG = value; OnPropertyChanged(); } }
        private byte _cubeColorB = 180;
        public byte CubeColorB { get => _cubeColorB; set { _cubeColorB = value; OnPropertyChanged(); } }

        private InventoryItemSummary _selectedInventoryItem;
        public InventoryItemSummary SelectedInventoryItem { get => _selectedInventoryItem; set { _selectedInventoryItem = value; OnPropertyChanged(); } }

        private string _newInvCategory = "Component";
        public string NewInvCategory { get => _newInvCategory; set { _newInvCategory = value ?? "Component"; OnPropertyChanged(); } }
        private string _newInvSubtype = "SteelPlate";
        public string NewInvSubtype { get => _newInvSubtype; set { _newInvSubtype = value ?? string.Empty; OnPropertyChanged(); } }
        private decimal _newInvAmount = 50;
        public decimal NewInvAmount { get => _newInvAmount; set { _newInvAmount = value; OnPropertyChanged(); } }

        private string _gridConstructionSummary = string.Empty;
        public string GridConstructionSummary { get => _gridConstructionSummary; set { _gridConstructionSummary = value; OnPropertyChanged(); } }

        private GridPreviewMode _previewMode = GridPreviewMode.SmartHybrid;
        public GridPreviewMode PreviewMode
        {
            get => _previewMode;
            set
            {
                if (_previewMode != value)
                {
                    _previewMode = value;
                    OnPropertyChanged();
                    _ = RefreshPreviewOnlyAsync();
                }
            }
        }

        public Array PreviewModes { get; } = Enum.GetValues(typeof(GridPreviewMode));

        private string _previewSummary = string.Empty;
        public string PreviewSummary { get => _previewSummary; set { _previewSummary = value; OnPropertyChanged(); } }

        private string _selectedSkin = string.Empty;
        public string SelectedSkin
        {
            get => _selectedSkin;
            set { _selectedSkin = value ?? string.Empty; OnPropertyChanged(); }
        }

        private PbScriptEntry _selectedPb;
        public PbScriptEntry SelectedPb
        {
            get => _selectedPb;
            set { _selectedPb = value; OnPropertyChanged(); }
        }

        private CustomDataEntry _selectedCustomData;
        public CustomDataEntry SelectedCustomData
        {
            get => _selectedCustomData;
            set { _selectedCustomData = value; OnPropertyChanged(); }
        }

        private string _customDataFilter = string.Empty;
        public string CustomDataFilter
        {
            get => _customDataFilter;
            set { _customDataFilter = value ?? string.Empty; OnPropertyChanged(); RefreshCustomDataItems(); }
        }

        private string _statusText = "Ready — Select a world to begin";
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            set { _isBusy = value; OnPropertyChanged(); }
        }

        public bool HasSelection => _selectedEntities.Count > 0 || SelectedEntity != null;
        public bool IsMultiSelected => _selectedEntities.Count > 1;
        public bool IsTwoGridsSelected => _selectedEntities.Count == 2 && _selectedEntities.All(IsGridKind);
        public bool IsTwoVoxelsSelected => _selectedEntities.Count == 2 && _selectedEntities.All(e => e.Kind == EntityKind.Voxel);
        public bool IsSingleSelected => !IsMultiSelected && SelectedEntity != null;
        public bool HasAnyGridSelected => _selectedEntities.Any(IsGridKind) || IsGridKind(SelectedEntity);
        public string MultiSelectSummaryText =>
            $"{_selectedEntities.Count} entities selected ({_selectedEntities.Count(IsGridKind)} grids, {_selectedEntities.Sum(e => e.BlockCount):#,##0} blocks)";

        private static bool IsGridKind(EntitySummary e) =>
            e != null && (e.Kind == EntityKind.LargeGrid || e.Kind == EntityKind.SmallGrid || e.Kind == EntityKind.Station);

        public bool IsGridSelected => IsSingleSelected && IsGridKind(SelectedEntity);
        public bool IsPlanetSelected => IsSingleSelected && SelectedEntity?.Kind == EntityKind.Planet;
        public bool IsVoxelSelected => IsSingleSelected && SelectedEntity?.Kind == EntityKind.Voxel;
        public bool IsCharacterSelected => IsSingleSelected && SelectedEntity?.Kind == EntityKind.Character;
        public bool IsFloatingSelected => IsSingleSelected && SelectedEntity?.Kind == EntityKind.FloatingObject;
        public bool IsMeteorSelected => IsSingleSelected && SelectedEntity?.Kind == EntityKind.Meteor;
        public bool IsModified => _session.IsModified;

        private double _groupMoveX;
        public double GroupMoveX { get => _groupMoveX; set { _groupMoveX = value; OnPropertyChanged(); } }

        private double _groupMoveY;
        public double GroupMoveY { get => _groupMoveY; set { _groupMoveY = value; OnPropertyChanged(); } }

        private double _groupMoveZ;
        public double GroupMoveZ { get => _groupMoveZ; set { _groupMoveZ = value; OnPropertyChanged(); } }

        public ICommand LoadWorldCommand { get; }
        public ICommand SaveWorldCommand { get; }
        public ICommand SetKindFilterCommand { get; }
        public ICommand RepairGridCommand { get; }
        public ICommand StopGridCommand { get; }
        public ICommand DeleteEntityCommand { get; }
        public ICommand CopyGpsCommand { get; }
        public ICommand UndoCommand { get; }
        public ICommand RedoCommand { get; }
        public ICommand ImportBlueprintCommand { get; }
        public ICommand ApplyPositionCommand { get; }
        public ICommand PasteGpsCommand { get; }
        public ICommand ApplyPlanetCommand { get; }
        public ICommand ApplyCharacterStatsCommand { get; }
        public ICommand ApplyFloatingAmountCommand { get; }

        // Grid / Construct Actions
        public ICommand ConvertToStationCommand { get; }
        public ICommand ConvertToShipCommand { get; }
        public ICommand ConvertHeavyArmorCommand { get; }
        public ICommand ConvertLightArmorCommand { get; }
        public ICommand SetGrid100BuildCommand { get; }
        public ICommand SetGrid0BuildCommand { get; }
        public ICommand EnableInertiaTensorCommand { get; }
        public ICommand SnapToPlanetCommand { get; }
        public ICommand SelectJoinedMechanicalCommand { get; }
        public ICommand SelectJoinedAllCommand { get; }
        public ICommand RotatePitchCommand { get; }
        public ICommand RotateYawCommand { get; }
        public ICommand RotateRollCommand { get; }
        public ICommand MirrorGridXCommand { get; }
        public ICommand MergeGridsCommand { get; }
        public ICommand MergeVoxelsCommand { get; }
        public ICommand RegeneratePlanetCommand { get; }
        public ICommand ReplaceCubesCommand { get; }
        public ICommand ApplyCubeColorCommand { get; }
        public ICommand PickCubeColorCommand { get; }
        public ICommand RecolorMatchingCubesCommand { get; }
        public ICommand AssignCubeOwnerCommand { get; }
        public ICommand AssignCubeBuiltByCommand { get; }
        public ICommand AddCubeInventoryCommand { get; }
        public ICommand RemoveCubeInventoryCommand { get; }

        public event Action<IReadOnlyCollection<long>> SelectEntitiesRequested;

        // Cube Actions
        public ICommand DeleteSelectedCubeCommand { get; }
        public ICommand NeutralizeCubeOwnerCommand { get; }
        public ICommand CompleteCubeBuildCommand { get; }
        public ICommand SkeletonCubeBuildCommand { get; }

        // Grid Customizer
        public ICommand ApplySkinCommand { get; }
        public ICommand SavePbScriptCommand { get; }
        public ICommand SaveCustomDataCommand { get; }
        public ICommand GroupMoveCommand { get; }

        public StudioViewModel()
        {
            LoadWorldCommand = new RelayCommand(async _ => await LoadSelectedWorldAsync(), _ => SelectedWorld != null && !IsBusy);
            SaveWorldCommand = new RelayCommand(async _ => await SaveWorldAsync(), _ => _session.IsWorldLoaded && !IsBusy);
            SetKindFilterCommand = new RelayCommand(p => KindFilter = p?.ToString() ?? "All");
            RepairGridCommand = new RelayCommand(_ => RepairSelectedGrid(), _ => HasAnyGridSelected);
            StopGridCommand = new RelayCommand(_ => StopSelectedGrid(), _ => HasAnyGridSelected);
            DeleteEntityCommand = new RelayCommand(_ => DeleteSelectedEntity(), _ => HasSelection);
            CopyGpsCommand = new RelayCommand(_ => CopySelectedGps(), _ => HasSelection);
            GroupMoveCommand = new RelayCommand(_ => GroupMoveSelected(), _ => HasSelection);
            UndoCommand = new RelayCommand(_ => { if (_session.Undo()) RefreshAfterEdit("Undid last action."); }, _ => _session.CanUndo);
            RedoCommand = new RelayCommand(_ => { if (_session.Redo()) RefreshAfterEdit("Redid action."); }, _ => _session.CanRedo);
            ImportBlueprintCommand = new RelayCommand(_ => ImportSelectedBlueprint(), _ => _session.IsWorldLoaded && SelectedBlueprint != null);
            ApplyPositionCommand = new RelayCommand(_ => ApplyPosition(), _ => SelectedDetail != null);
            PasteGpsCommand = new RelayCommand(_ => PasteGps(), _ => SelectedDetail != null && !string.IsNullOrWhiteSpace(PasteGpsInput));
            ApplyPlanetCommand = new RelayCommand(_ => ApplyPlanet(), _ => IsPlanetSelected && SelectedDetail != null);
            ApplyCharacterStatsCommand = new RelayCommand(_ => ApplyCharacterStats(), _ => IsCharacterSelected && SelectedDetail != null);
            ApplyFloatingAmountCommand = new RelayCommand(_ => ApplyFloatingAmount(), _ => IsFloatingSelected && SelectedDetail != null);

            ConvertToStationCommand = new RelayCommand(_ => RunGridAction(() => _session.ConvertGridStatic(SelectedEntity.EntityId, true), "Converted to Station."), _ => IsGridSelected);
            ConvertToShipCommand = new RelayCommand(_ => RunGridAction(() => _session.ConvertGridStatic(SelectedEntity.EntityId, false), "Converted to Ship."), _ => IsGridSelected);
            ConvertHeavyArmorCommand = new RelayCommand(_ => RunGridCountAction(() => _session.ConvertGridArmor(SelectedEntity.EntityId, true), "blocks to Heavy Armor"), _ => IsGridSelected);
            ConvertLightArmorCommand = new RelayCommand(_ => RunGridCountAction(() => _session.ConvertGridArmor(SelectedEntity.EntityId, false), "blocks to Light Armor"), _ => IsGridSelected);
            SetGrid100BuildCommand = new RelayCommand(_ => RunGridCountAction(() => _session.SetGridBuildPercent(SelectedEntity.EntityId, 1.0f), "blocks set to 100%"), _ => IsGridSelected);
            SetGrid0BuildCommand = new RelayCommand(_ => RunGridCountAction(() => _session.SetGridBuildPercent(SelectedEntity.EntityId, 0.005f), "blocks set to 0% framework"), _ => IsGridSelected);
            EnableInertiaTensorCommand = new RelayCommand(_ => RunGridCountAction(() => _session.EnableGridInertiaTensor(SelectedEntity.EntityId), "rotors/pistons enabled Inertia Tensor"), _ => IsGridSelected);
            SnapToPlanetCommand = new RelayCommand(_ => RunGridAction(() => _session.SnapGridAboveNearestPlanet(SelectedEntity.EntityId, 150.0), "Snapped grid +150m above nearest planet."), _ => IsGridSelected);
            SelectJoinedMechanicalCommand = new RelayCommand(_ => SelectJoinedGrids(false), _ => IsGridSelected);
            SelectJoinedAllCommand = new RelayCommand(_ => SelectJoinedGrids(true), _ => IsGridSelected);
            RotatePitchCommand = new RelayCommand(_ => RunGridAction(() => _session.RotateGrid90(SelectedEntity.EntityId, 0), "Rotated grid +90° Pitch (X)."), _ => IsGridSelected);
            RotateYawCommand = new RelayCommand(_ => RunGridAction(() => _session.RotateGrid90(SelectedEntity.EntityId, 1), "Rotated grid +90° Yaw (Y)."), _ => IsGridSelected);
            RotateRollCommand = new RelayCommand(_ => RunGridAction(() => _session.RotateGrid90(SelectedEntity.EntityId, 2), "Rotated grid +90° Roll (Z)."), _ => IsGridSelected);
            MirrorGridXCommand = new RelayCommand(_ => RunGridCountAction(() => _session.MirrorGridX(SelectedEntity.EntityId), "blocks mirrored on X"), _ => IsGridSelected);
            MergeGridsCommand = new RelayCommand(_ => MergeTwoGrids(), _ => IsTwoGridsSelected);
            MergeVoxelsCommand = new RelayCommand(async _ => await MergeTwoVoxelsAsync(), _ => IsTwoVoxelsSelected);
            RegeneratePlanetCommand = new RelayCommand(_ => RegenerateSelectedPlanet(), _ => IsPlanetSelected && SelectedDetail != null);
            ReplaceCubesCommand = new RelayCommand(_ => ReplaceSelectedCubes(), _ => IsGridSelected && HasSelectedCube && !string.IsNullOrWhiteSpace(ReplaceToSubtype));
            ApplyCubeColorCommand = new RelayCommand(_ => ApplySelectedCubeColor(), _ => IsGridSelected && HasSelectedCube);
            PickCubeColorCommand = new RelayCommand(_ => PickAndApplyCubeColor(), _ => IsGridSelected && HasSelectedCube);
            RecolorMatchingCubesCommand = new RelayCommand(_ => RecolorMatchingCubes(), _ => IsGridSelected && HasSelectedCube);
            AssignCubeOwnerCommand = new RelayCommand(_ => SetSelectedCubeOwner(SelectedPlayer?.IdentityId ?? 0), _ => IsGridSelected && HasSelectedCube);
            AssignCubeBuiltByCommand = new RelayCommand(_ => AssignSelectedCubeBuiltBy(), _ => IsGridSelected && HasSelectedCube);
            AddCubeInventoryCommand = new RelayCommand(_ => AddCubeInventory(), _ => IsGridSelected && HasSelectedCube);
            RemoveCubeInventoryCommand = new RelayCommand(_ => RemoveCubeInventory(), _ => IsGridSelected && HasSelectedCube && SelectedInventoryItem != null);

            DeleteSelectedCubeCommand = new RelayCommand(_ => DeleteSelectedCube(), _ => IsGridSelected && HasSelectedCube);
            NeutralizeCubeOwnerCommand = new RelayCommand(_ => SetSelectedCubeOwner(0), _ => IsGridSelected && HasSelectedCube);
            CompleteCubeBuildCommand = new RelayCommand(_ => SetSelectedCubeBuild(1.0f), _ => IsGridSelected && HasSelectedCube);
            SkeletonCubeBuildCommand = new RelayCommand(_ => SetSelectedCubeBuild(0.005f), _ => IsGridSelected && HasSelectedCube);

            ApplySkinCommand = new RelayCommand(_ => ApplySkin(), _ => IsGridSelected);
            SavePbScriptCommand = new RelayCommand(_ => SavePbScript(), _ => SelectedPb != null);
            SaveCustomDataCommand = new RelayCommand(_ => SaveCustomData(), _ => SelectedCustomData != null);
        }

        public async Task InitializeAsync()
        {
            LoadSavedSettings();
            IsBusy = true;
            StatusText = "Scanning Space Engineers saves...";
            try
            {
                var worlds = await _session.DiscoverWorldsAsync();
                Worlds.Clear();
                foreach (var w in worlds)
                    Worlds.Add(w);
                if (Worlds.Count > 0)
                    SelectedWorld = Worlds[0];

                StatusText = $"Found {Worlds.Count} world(s). Scanning blueprints...";
                IsBusy = false;

                var blueprints = await _session.ScanBlueprintsAsync();
                _allBlueprints = blueprints;
                ApplyBlueprintFilter();
                if (!IsBusy)
                    StatusText = $"Found {Worlds.Count} world(s) and {_allBlueprints.Count} blueprint(s).";
            }
            catch (Exception ex)
            {
                StatusText = $"Initialization error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public async Task LoadSelectedWorldAsync()
        {
            if (SelectedWorld == null) return;
            IsBusy = true;
            try
            {
                var progress = new Progress<string>(msg => StatusText = msg);
                _allEntities = await _session.LoadWorldAsync(SelectedWorld, progress);
                ApplyEntityFilter();
                WorldPlayers.Clear();
                foreach (var p in _session.GetWorldPlayers())
                    WorldPlayers.Add(p);
                SelectedPlayer = WorldPlayers.FirstOrDefault();
                StatusText = $"Loaded '{SelectedWorld.Name}' — {_allEntities.Count:#,##0} entities.";
                OnPropertyChanged(nameof(IsModified));
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText("studio-error.log", ex.ToString());
                StatusText = $"Load failed ({ex.TargetSite?.Name}): {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SaveWorldAsync()
        {
            IsBusy = true;
            try
            {
                var progress = new Progress<string>(msg => StatusText = msg);
                await _session.SaveWorldAsync(progress);
                OnPropertyChanged(nameof(IsModified));
            }
            catch (Exception ex)
            {
                StatusText = $"Save failed: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task LoadSelectedEntityDetailsAsync(EntitySummary entity)
        {
            _selectionCts?.Cancel();
            _selectionCts?.Dispose();
            _selectionCts = new CancellationTokenSource();
            var ct = _selectionCts.Token;

            if (entity == null || !IsGridSelected)
            {
                CurrentInspection = null;
                _allCubes = new List<CubeSummary>();
                ApplyCubeFilter();
                if (entity?.Kind == EntityKind.Planet)
                {
                    try
                    {
                        var pMesh = await _session.BuildPlanetMeshDataAsync(entity.EntityId, ct);
                        var pModel = await Task.Run(() => BuildFrozenWpfModel(pMesh), ct);
                        if (!ct.IsCancellationRequested)
                        {
                            PreviewModel = pModel;
                            PreviewWireframe = null;
                            PreviewSummary = $"Planet: {SelectedDetail?.PlanetGenerator ?? entity.DisplayName} | Radius: {(SelectedDetail?.PlanetRadius ?? 0f) / 1000f:0.0} km | Triangles: {pMesh.RenderedTriangles:#,##0}";
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch
                    {
                        PreviewModel = null;
                        PreviewSummary = string.Empty;
                    }
                }
                else
                {
                    PreviewModel = null;
                    PreviewWireframe = null;
                    PreviewSummary = string.Empty;
                }
                return;
            }

            try
            {
                var inspectTask = _session.InspectGridAsync(entity.EntityId, ct);
                var meshTask = _session.BuildGridMeshDataAsync(entity.EntityId, PreviewMode, 600000, ct);
                var constTask = _session.GetGridConstructionAsync(entity.EntityId, ct);
                await Task.WhenAll(inspectTask, meshTask, constTask);
                if (ct.IsCancellationRequested) return;

                CurrentInspection = inspectTask.Result;
                _allCubes = inspectTask.Result?.Cubes ?? new List<CubeSummary>();
                ApplyCubeFilter();
                RefreshCustomizerLists();

                GridConstruction.Clear();
                foreach (var c in constTask.Result.Components)
                    GridConstruction.Add(c);
                GridConstructionSummary = $"Total Blocks: {constTask.Result.TotalBlocks:#,##0} | Total PCU: {constTask.Result.TotalPcu:#,##0} | Damaged: {constTask.Result.DamagedBlocks:#,##0} | Est. Build Time: {constTask.Result.FormattedBuildTime}";

                AvailableCubeSubtypes.Clear();
                foreach (var s in _session.GetAvailableCubeSubtypes(entity.Kind != EntityKind.SmallGrid))
                    AvailableCubeSubtypes.Add(s);

                var meshData = meshTask.Result;
                var modelGroup = await Task.Run(() => BuildFrozenWpfModel(meshData), ct);
                if (ct.IsCancellationRequested) return;

                PreviewModel = modelGroup;
                PreviewSummary = FormatPreviewSummary(meshData);
                StatusText = $"{entity.DisplayName}: {meshData.TotalBlocks:#,##0} blocks ({meshData.RenderedTriangles:#,##0} triangles)";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                StatusText = $"Inspect error: {ex.Message}";
            }
        }

        private string FormatPreviewSummary(GridMeshData meshData)
        {
            if (meshData == null) return string.Empty;
            var hullTag = meshData.UsedFallbackHull ? " (Budget Fallback)" : string.Empty;
            return $"Blocks: {meshData.TotalBlocks:#,##0} | Triangles: {meshData.RenderedTriangles:#,##0} | Colors: {meshData.Buckets.Count}{hullTag}";
        }

        private async Task RefreshPreviewOnlyAsync()
        {
            if (SelectedEntity == null || !IsGridKind(SelectedEntity)) return;
            try
            {
                var meshData = await _session.BuildGridMeshDataAsync(SelectedEntity.EntityId, PreviewMode, 600000);
                var modelGroup = await Task.Run(() => BuildFrozenWpfModel(meshData));
                PreviewModel = modelGroup;
                PreviewSummary = FormatPreviewSummary(meshData);
            }
            catch (Exception ex)
            {
                StatusText = $"Preview error: {ex.Message}";
            }
        }

        private static Model3DGroup BuildFrozenWpfModel(GridMeshData data)
        {
            var group = new Model3DGroup();
            if (data == null)
            {
                group.Freeze();
                return group;
            }

            if (data.Buckets.Count > 0)
            {
                foreach (var bucket in data.Buckets)
                {
                    if (bucket.Positions.Count == 0 || bucket.TriangleIndices.Count == 0)
                        continue;

                    var geom = BuildFrozenGeometry(bucket.Positions, bucket.TriangleIndices,
                        System.Windows.Media.Color.FromRgb(bucket.R, bucket.G, bucket.B));
                    group.Children.Add(geom);
                }
            }
            else if (data.Positions.Count > 0 && data.TriangleIndices.Count > 0)
            {
                var geom = BuildFrozenGeometry(data.Positions, data.TriangleIndices,
                    System.Windows.Media.Color.FromRgb(90, 110, 138));
                group.Children.Add(geom);
            }

            group.Freeze();
            return group;
        }

        private static GeometryModel3D BuildFrozenGeometry(List<MeshPoint3> positions, List<int> triangleIndices, System.Windows.Media.Color color)
        {
            var mesh = new MeshGeometry3D();
            var pts = new Point3DCollection(positions.Count);
            foreach (var p in positions)
                pts.Add(new Point3D(p.X, p.Y, p.Z));
            pts.Freeze();

            var indices = new Int32Collection(triangleIndices);
            indices.Freeze();

            mesh.Positions = pts;
            mesh.TriangleIndices = indices;
            mesh.Freeze();

            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var material = new DiffuseMaterial(brush);
            material.Freeze();

            var geom = new GeometryModel3D(mesh, material);
            geom.Freeze();
            return geom;
        }

        private void SelectJoinedGrids(bool includeConnectorsAndLandingGear)
        {
            if (SelectedEntity == null) return;
            var ids = _session.GetJoinedGridIds(SelectedEntity.EntityId, includeConnectorsAndLandingGear);
            if (ids.Count > 0)
            {
                SelectEntitiesRequested?.Invoke(ids);
                StatusText = $"Selected {ids.Count} joined grid(s) ({(includeConnectorsAndLandingGear ? "Mechanical + Connectors" : "Mechanical Only")}).";
            }
        }

        private void RepairSelectedGrid()
        {
            var targets = (_selectedEntities.Count > 0 ? _selectedEntities : (SelectedEntity != null ? new List<EntitySummary> { SelectedEntity } : new List<EntitySummary>()))
                .Where(IsGridKind).ToList();
            if (targets.Count == 0) return;

            int totalRepaired = 0;
            foreach (var g in targets)
                totalRepaired += _session.RepairGrid(g.EntityId);

            StatusText = totalRepaired > 0 ? $"Repaired {totalRepaired:#,##0} block(s) across {targets.Count} grid(s)." : "No damaged blocks found.";
            OnPropertyChanged(nameof(IsModified));
            if (SelectedEntity != null)
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
        }

        private void StopSelectedGrid()
        {
            var targets = (_selectedEntities.Count > 0 ? _selectedEntities : (SelectedEntity != null ? new List<EntitySummary> { SelectedEntity } : new List<EntitySummary>()))
                .Where(IsGridKind).ToList();
            if (targets.Count == 0) return;

            int stopped = 0;
            foreach (var g in targets)
                if (_session.ResetGridVelocity(g.EntityId)) stopped++;

            if (stopped > 0)
                RefreshAfterEdit($"Stopped {stopped} grid(s).");
        }

        private void DeleteSelectedEntity()
        {
            var ids = _selectedEntities.Count > 0
                ? _selectedEntities.Select(e => e.EntityId).ToList()
                : (SelectedEntity != null ? new List<long> { SelectedEntity.EntityId } : new List<long>());
            if (ids.Count == 0) return;

            int removed = _session.DeleteEntities(ids);
            if (removed > 0)
                RefreshAfterEdit($"Deleted {removed} entity(s).");
        }

        private void CopySelectedGps()
        {
            var tags = (_selectedEntities.Count > 0 ? _selectedEntities : (SelectedEntity != null ? new List<EntitySummary> { SelectedEntity } : new List<EntitySummary>()))
                .Select(e => e.GpsTag)
                .Where(t => !string.IsNullOrEmpty(t))
                .ToList();
            if (tags.Count == 0) return;

            var text = string.Join(Environment.NewLine, tags);
            Clipboard.SetText(text);
            StatusText = tags.Count == 1 ? $"Copied GPS: {tags[0]}" : $"Copied {tags.Count} GPS coordinates to clipboard.";
        }

        public void UpdateSelectedEntities(System.Collections.IList items)
        {
            _selectedEntities = items?.OfType<EntitySummary>().ToList() ?? new List<EntitySummary>();
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(IsMultiSelected));
            OnPropertyChanged(nameof(IsTwoGridsSelected));
            OnPropertyChanged(nameof(IsTwoVoxelsSelected));
            OnPropertyChanged(nameof(IsSingleSelected));
            OnPropertyChanged(nameof(HasAnyGridSelected));
            OnPropertyChanged(nameof(MultiSelectSummaryText));
            OnPropertyChanged(nameof(IsGridSelected));
            OnPropertyChanged(nameof(IsPlanetSelected));
            OnPropertyChanged(nameof(IsVoxelSelected));
            OnPropertyChanged(nameof(IsCharacterSelected));
            OnPropertyChanged(nameof(IsFloatingSelected));
            OnPropertyChanged(nameof(IsMeteorSelected));
        }

        private void GroupMoveSelected()
        {
            var ids = _selectedEntities.Count > 0
                ? _selectedEntities.Select(e => e.EntityId).ToList()
                : (SelectedEntity != null ? new List<long> { SelectedEntity.EntityId } : new List<long>());
            if (ids.Count == 0) return;

            int moved = _session.GroupMoveEntities(ids, GroupMoveX, GroupMoveY, GroupMoveZ);
            if (moved > 0)
            {
                if (SelectedEntity != null)
                    SelectedDetail = _session.GetEntityDetail(SelectedEntity.EntityId);
                RefreshAfterEdit($"Moved {moved} entity(s) by ({GroupMoveX}, {GroupMoveY}, {GroupMoveZ}).");
            }
        }

        public async Task LoadWorldFromFileAsync(string sandboxSbcPath)
        {
            try
            {
                var info = _session.CreateWorldInfoFromSandbox(sandboxSbcPath);
                var existing = Worlds.FirstOrDefault(w => string.Equals(w.SandboxPath, info.SandboxPath, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    Worlds.Insert(0, info);
                    existing = info;
                }
                SelectedWorld = existing;
                await LoadSelectedWorldAsync();
            }
            catch (Exception ex)
            {
                StatusText = $"Browse load failed: {ex.Message}";
            }
        }

        private static string SettingsFilePath => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SEToolbox",
            "studio-settings.cfg");

        public static void LoadSavedSettings()
        {
            try
            {
                if (!System.IO.File.Exists(SettingsFilePath)) return;
                var lines = System.IO.File.ReadAllLines(SettingsFilePath);
                string bin = lines.Length > 0 ? lines[0] : null;
                string content = lines.Length > 1 ? lines[1] : null;
                string userData = lines.Length > 2 ? lines[2] : null;
                SeKernelHost.Configure(bin, content, userData);
            }
            catch { }
        }

        public async Task SaveAndReloadSettingsAsync(string binPath, string contentPath, string userDataPath)
        {
            var dir = System.IO.Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllLines(SettingsFilePath, new[] { binPath ?? "", contentPath ?? "", userDataPath ?? "" });
            SeKernelHost.Configure(binPath, contentPath, userDataPath);
            await InitializeAsync();
        }

        private void ImportSelectedBlueprint()
        {
            if (SelectedBlueprint == null) return;
            int count = _session.ImportBlueprintNearPlayer(SelectedBlueprint.FilePath, -50);
            if (count > 0)
                RefreshAfterEdit($"Imported '{SelectedBlueprint.Name}' ({count} grid(s)).");
        }

        private void ApplyPosition()
        {
            if (SelectedDetail == null) return;
            if (_session.UpdateEntityPosition(SelectedDetail.EntityId, SelectedDetail.PosX, SelectedDetail.PosY, SelectedDetail.PosZ))
            {
                SelectedDetail = _session.GetEntityDetail(SelectedDetail.EntityId);
                RefreshAfterEdit($"Moved {SelectedDetail.DisplayName} to ({SelectedDetail.PosX:N1}, {SelectedDetail.PosY:N1}, {SelectedDetail.PosZ:N1}).");
            }
        }

        private void PasteGps()
        {
            if (SelectedDetail == null) return;
            if (_session.PasteGpsPosition(SelectedDetail.EntityId, PasteGpsInput))
            {
                SelectedDetail = _session.GetEntityDetail(SelectedDetail.EntityId);
                PasteGpsInput = string.Empty;
                RefreshAfterEdit($"Teleported {SelectedDetail.DisplayName} to GPS coordinates.");
            }
            else
            {
                StatusText = "Invalid GPS string. Expected format: GPS:Name:X:Y:Z:";
            }
        }

        private void ApplyPlanet()
        {
            if (SelectedDetail == null) return;
            if (_session.UpdatePlanetProperties(SelectedDetail.EntityId, SelectedDetail.PlanetRadius, SelectedDetail.PlanetSeed))
                RefreshAfterEdit($"Updated planet {SelectedDetail.DisplayName} (Radius {SelectedDetail.PlanetRadius:N0} m, Seed {SelectedDetail.PlanetSeed}).");
        }

        private void ApplyCharacterStats()
        {
            if (SelectedDetail == null) return;
            if (_session.UpdateCharacterStats(SelectedDetail.EntityId, SelectedDetail.CharacterHealth, SelectedDetail.CharacterEnergy, SelectedDetail.CharacterOxygen))
                RefreshAfterEdit($"Updated character stats for {SelectedDetail.DisplayName}.");
        }

        private void ApplyFloatingAmount()
        {
            if (SelectedDetail == null) return;
            if (_session.UpdateFloatingAmount(SelectedDetail.EntityId, SelectedDetail.FloatingAmount))
                RefreshAfterEdit($"Updated {SelectedDetail.FloatingItemSubtype} amount to {SelectedDetail.FloatingAmount}.");
        }

        private void RunGridAction(Func<bool> action, string successMsg)
        {
            if (SelectedEntity == null) return;
            if (action())
            {
                SelectedDetail = _session.GetEntityDetail(SelectedEntity.EntityId);
                RefreshAfterEdit(successMsg);
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void RunGridCountAction(Func<int> action, string suffix)
        {
            if (SelectedEntity == null) return;
            int count = action();
            RefreshAfterEdit($"{count:#,##0} {suffix}.");
            _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
        }

        private void DeleteSelectedCube()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            if (_session.DeleteCube(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName))
            {
                RefreshAfterEdit($"Deleted cube {SelectedCube.FriendlyName}.");
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void SetSelectedCubeOwner(long ownerId)
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            if (_session.SetCubeOwner(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, ownerId))
            {
                StatusText = $"Set {SelectedCube.FriendlyName} owner to {ownerId}.";
                OnPropertyChanged(nameof(IsModified));
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void SetSelectedCubeBuild(float pct)
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            if (_session.SetCubeBuildPercent(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, pct))
            {
                StatusText = $"Set {SelectedCube.FriendlyName} build to {pct * 100:0}%.";
                OnPropertyChanged(nameof(IsModified));
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void RefreshCustomizerLists()
        {
            PbScripts.Clear();
            OwnerPcus.Clear();
            if (SelectedEntity == null || !IsGridSelected)
            {
                CustomDataItems.Clear();
                return;
            }

            foreach (var pb in _session.GetProgrammableBlocks(SelectedEntity.EntityId))
                PbScripts.Add(pb);
            SelectedPb = PbScripts.FirstOrDefault();

            foreach (var pcu in _session.GetOwnerPcu(SelectedEntity.EntityId))
                OwnerPcus.Add(pcu);

            RefreshCustomDataItems();
        }

        private void RefreshCustomDataItems()
        {
            CustomDataItems.Clear();
            if (SelectedEntity == null || !IsGridSelected) return;
            foreach (var cd in _session.GetCustomDataBlocks(SelectedEntity.EntityId, CustomDataFilter))
                CustomDataItems.Add(cd);
            SelectedCustomData = CustomDataItems.FirstOrDefault();
        }

        private void ApplySkin()
        {
            if (SelectedEntity == null) return;
            int changed = _session.ApplyArmorSkin(SelectedEntity.EntityId, SelectedSkin);
            StatusText = $"Applied skin '{(string.IsNullOrWhiteSpace(SelectedSkin) ? "<Cleared>" : SelectedSkin)}' to {changed:#,##0} block(s).";
            OnPropertyChanged(nameof(IsModified));
            _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
        }

        private void SavePbScript()
        {
            if (_session.SaveProgrammableBlockScript(SelectedPb, SelectedPb?.Program))
            {
                StatusText = $"Saved script on {SelectedPb.BlockName}.";
                OnPropertyChanged(nameof(IsModified));
            }
        }

        private void SaveCustomData()
        {
            if (_session.SaveCustomData(SelectedCustomData, SelectedCustomData?.CustomData))
            {
                StatusText = $"Saved CustomData on {SelectedCustomData.BlockName}.";
                OnPropertyChanged(nameof(IsModified));
            }
        }

        private void RefreshCubeInventory()
        {
            CubeInventory.Clear();
            if (SelectedEntity == null || SelectedCube == null) return;
            foreach (var item in _session.GetCubeInventory(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName))
                CubeInventory.Add(item);
        }

        private void AddCubeInventory()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            if (_session.AddCubeInventoryItem(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, NewInvCategory, NewInvSubtype, NewInvAmount))
            {
                RefreshCubeInventory();
                StatusText = $"Added {NewInvSubtype} x{NewInvAmount} to {SelectedCube.FriendlyName}.";
                OnPropertyChanged(nameof(IsModified));
            }
            else
            {
                StatusText = $"{SelectedCube.FriendlyName} does not have an inventory component.";
            }
        }

        private void RemoveCubeInventory()
        {
            if (SelectedEntity == null || SelectedCube == null || SelectedInventoryItem == null) return;
            int idx = CubeInventory.IndexOf(SelectedInventoryItem);
            if (_session.RemoveCubeInventoryItem(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, idx))
            {
                RefreshCubeInventory();
                StatusText = "Removed inventory item.";
                OnPropertyChanged(nameof(IsModified));
            }
        }

        private void ReplaceSelectedCubes()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            int count = _session.ReplaceCubes(SelectedEntity.EntityId, SelectedCube.SubtypeName, ReplaceToSubtype);
            if (count > 0)
            {
                RefreshAfterEdit($"Replaced {count:#,##0} '{SelectedCube.SubtypeName}' -> '{ReplaceToSubtype}'.");
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void ApplySelectedCubeColor()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            if (_session.SetCubeColor(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, CubeColorR, CubeColorG, CubeColorB))
            {
                StatusText = $"Colored {SelectedCube.FriendlyName} RGB({CubeColorR},{CubeColorG},{CubeColorB}).";
                OnPropertyChanged(nameof(IsModified));
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void PickAndApplyCubeColor()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            using (var dlg = new System.Windows.Forms.ColorDialog
            {
                FullOpen = true,
                Color = System.Drawing.Color.FromArgb(SelectedCube.ColorR, SelectedCube.ColorG, SelectedCube.ColorB)
            })
            {
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    CubeColorR = dlg.Color.R;
                    CubeColorG = dlg.Color.G;
                    CubeColorB = dlg.Color.B;
                    ApplySelectedCubeColor();
                }
            }
        }

        private void RecolorMatchingCubes()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            int count = _session.SetMatchingCubesColor(SelectedEntity.EntityId, SelectedCube.SubtypeName, CubeColorR, CubeColorG, CubeColorB);
            if (count > 0)
            {
                StatusText = $"Recolored {count:#,##0} '{SelectedCube.FriendlyName}' block(s) to RGB({CubeColorR},{CubeColorG},{CubeColorB}).";
                OnPropertyChanged(nameof(IsModified));
                _ = LoadSelectedEntityDetailsAsync(SelectedEntity);
            }
        }

        private void AssignSelectedCubeBuiltBy()
        {
            if (SelectedEntity == null || SelectedCube == null) return;
            long id = SelectedPlayer?.IdentityId ?? 0;
            if (_session.SetCubeBuiltBy(SelectedEntity.EntityId, SelectedCube.MinX, SelectedCube.MinY, SelectedCube.MinZ, SelectedCube.SubtypeName, id))
            {
                StatusText = $"Set BuiltBy on {SelectedCube.FriendlyName} to {id}.";
                OnPropertyChanged(nameof(IsModified));
            }
        }

        private void RegenerateSelectedPlanet()
        {
            if (SelectedDetail == null) return;
            if (_session.RegeneratePlanet(SelectedDetail.EntityId, SelectedDetail.PlanetSeed, SelectedDetail.PlanetRadius))
                RefreshAfterEdit($"Marked planet '{SelectedDetail.DisplayName}' for regeneration (Seed {SelectedDetail.PlanetSeed}, Radius {SelectedDetail.PlanetRadius:N0} m).");
        }

        private void MergeTwoGrids()
        {
            if (_selectedEntities.Count != 2) return;
            if (_session.MergeGrids(_selectedEntities[0].EntityId, _selectedEntities[1].EntityId))
                RefreshAfterEdit($"Merged '{_selectedEntities[1].DisplayName}' into '{_selectedEntities[0].DisplayName}'.");
            else
                StatusText = "Cannot merge grids (both must be the same grid size: Large or Small).";
        }

        private async Task MergeTwoVoxelsAsync()
        {
            if (_selectedEntities.Count != 2) return;
            IsBusy = true;
            try
            {
                string mergedName = await _session.MergeVoxelsAsync(_selectedEntities[0].EntityId, _selectedEntities[1].EntityId);
                RefreshAfterEdit($"Merged asteroids into '{mergedName}'.");
            }
            catch (Exception ex)
            {
                StatusText = $"Voxel merge failed: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void RefreshAfterEdit(string status)
        {
            _allEntities = _session.GetEntitySummaries();
            ApplyEntityFilter();
            StatusText = status;
            OnPropertyChanged(nameof(IsModified));
        }

        private void ApplyEntityFilter()
        {
            var q = _searchQuery.Trim();
            IEnumerable<EntitySummary> query = _allEntities;

            if (_kindFilter == "Grids")
                query = query.Where(e => e.Kind == EntityKind.LargeGrid || e.Kind == EntityKind.SmallGrid || e.Kind == EntityKind.Station);
            else if (_kindFilter == "Planets")
                query = query.Where(e => e.Kind == EntityKind.Planet);
            else if (_kindFilter == "Voxels")
                query = query.Where(e => e.Kind == EntityKind.Voxel);
            else if (_kindFilter == "Players")
                query = query.Where(e => e.Kind == EntityKind.Character);

            if (!string.IsNullOrEmpty(q))
                query = query.Where(e => e.DisplayName != null && e.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);

            FilteredEntities.Clear();
            foreach (var item in query)
                FilteredEntities.Add(item);
        }

        private void ApplyCubeFilter()
        {
            var q = _cubeFilter.Trim();
            var query = string.IsNullOrEmpty(q)
                ? _allCubes
                : _allCubes.Where(c =>
                    (c.FriendlyName != null && c.FriendlyName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (c.SubtypeName != null && c.SubtypeName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));

            FilteredCubes.Clear();
            foreach (var c in query)
                FilteredCubes.Add(c);
        }

        private void ApplyBlueprintFilter()
        {
            var q = _blueprintFilter.Trim();
            var query = string.IsNullOrEmpty(q)
                ? _allBlueprints
                : _allBlueprints.Where(b => b.Name != null && b.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);

            FilteredBlueprints.Clear();
            foreach (var b in query)
                FilteredBlueprints.Add(b);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
