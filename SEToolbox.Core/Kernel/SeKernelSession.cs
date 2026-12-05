using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Sandbox.Common.ObjectBuilders;
using SEToolbox.Interop;
using SEToolbox.Services;
using SEToolbox.Support;
using VRage.Game;
using VRage.Game.ObjectBuilders.Components;
using VRage.ObjectBuilders;
using VRageMath;

namespace SEToolbox.Core.Kernel
{
    /// <summary>
    /// Headless, async/await Space Engineers world session.
    /// Zero WPF / Dispatcher / BackgroundWorker dependencies.
    /// </summary>
    public sealed class SeKernelSession
    {
        private MyObjectBuilder_Checkpoint _checkpoint;
        private MyObjectBuilder_Sector _sector;
        private readonly UndoManager _undoManager = new UndoManager();

        public WorldInfo ActiveWorld { get; private set; }
        public bool IsWorldLoaded => _checkpoint != null && _sector != null;
        public bool IsModified { get; private set; }
        public bool CanUndo => _undoManager.CanUndo;
        public bool CanRedo => _undoManager.CanRedo;
        public Vector3D PlayerPosition { get; private set; }

        public Task<List<WorldInfo>> DiscoverWorldsAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                SeKernelHost.Initialize();
                var savesRoot = Path.Combine(SeKernelHost.UserDataPath, "Saves");
                var results = new ConcurrentBag<WorldInfo>();

                if (!Directory.Exists(savesRoot))
                    return new List<WorldInfo>();

                var sbcFiles = new List<string>();
                foreach (var userDir in Directory.GetDirectories(savesRoot))
                {
                    foreach (var worldDir in Directory.GetDirectories(userDir))
                    {
                        var candidate = Path.Combine(worldDir, "Sandbox.sbc");
                        if (File.Exists(candidate))
                            sbcFiles.Add(candidate);
                    }
                }

                var cachePath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "SEToolbox",
                    "world-cache.tsv");
                var cachedEntries = LoadWorldScanCache(cachePath);
                bool cacheDirty = false;
                var updatedCache = new ConcurrentDictionary<string, (long Ticks, long Size, string Name, string GameMode, string SectorPath)>(StringComparer.OrdinalIgnoreCase);

                Parallel.ForEach(sbcFiles, new ParallelOptions { CancellationToken = ct }, sbcPath =>
                {
                    try
                    {
                        var dir = Path.GetDirectoryName(sbcPath);
                        if (string.IsNullOrEmpty(dir)) return;

                        var fi = new FileInfo(sbcPath);
                        long ticks = fi.LastWriteTimeUtc.Ticks;
                        long size = fi.Length;

                        if (cachedEntries.TryGetValue(sbcPath, out var cached) &&
                            cached.Ticks == ticks && cached.Size == size &&
                            !string.IsNullOrEmpty(cached.SectorPath) && File.Exists(cached.SectorPath))
                        {
                            updatedCache[sbcPath] = cached;
                            results.Add(new WorldInfo
                            {
                                Name = cached.Name,
                                DirectoryPath = dir,
                                SandboxPath = sbcPath,
                                SectorPath = cached.SectorPath,
                                LastSavedUtc = new DateTime(ticks, DateTimeKind.Utc),
                                GameMode = cached.GameMode
                            });
                            return;
                        }

                        var sectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbs");
                        var binSectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbsB5");
                        var resolvedSector = File.Exists(sectorPath) ? sectorPath : (File.Exists(binSectorPath) ? binSectorPath : null);
                        if (resolvedSector == null)
                            return;

                        string name = Path.GetFileName(dir);
                        string gameMode = "Unknown";
                        if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Checkpoint>(sbcPath, out var cp, out _, out _))
                        {
                            if (!string.IsNullOrWhiteSpace(cp.SessionName))
                                name = cp.SessionName;
                            gameMode = cp.Settings?.GameMode.ToString() ?? "Survival";
                        }

                        cacheDirty = true;
                        updatedCache[sbcPath] = (ticks, size, name, gameMode, resolvedSector);
                        results.Add(new WorldInfo
                        {
                            Name = name,
                            DirectoryPath = dir,
                            SandboxPath = sbcPath,
                            SectorPath = resolvedSector,
                            LastSavedUtc = new DateTime(ticks, DateTimeKind.Utc),
                            GameMode = gameMode
                        });
                    }
                    catch
                    {
                        // Skip unreadable/corrupt save folders
                    }
                });

                if (cacheDirty || updatedCache.Count != cachedEntries.Count)
                    SaveWorldScanCache(cachePath, updatedCache);

                return results.OrderByDescending(w => w.LastSavedUtc).ToList();
            }, ct);
        }

        private static Dictionary<string, (long Ticks, long Size, string Name, string GameMode, string SectorPath)> LoadWorldScanCache(string cachePath)
        {
            var dict = new Dictionary<string, (long, long, string, string, string)>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(cachePath)) return dict;
                foreach (var line in File.ReadAllLines(cachePath))
                {
                    var parts = line.Split('\t');
                    if (parts.Length >= 6 &&
                        long.TryParse(parts[1], out long ticks) &&
                        long.TryParse(parts[2], out long size))
                    {
                        dict[parts[0]] = (ticks, size, parts[3], parts[4], parts[5]);
                    }
                }
            }
            catch { }
            return dict;
        }

        private static void SaveWorldScanCache(string cachePath, ConcurrentDictionary<string, (long Ticks, long Size, string Name, string GameMode, string SectorPath)> entries)
        {
            try
            {
                var dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var lines = entries.Select(kv => string.Join("\t",
                    SanitizeCacheField(kv.Key),
                    kv.Value.Ticks.ToString(),
                    kv.Value.Size.ToString(),
                    SanitizeCacheField(kv.Value.Name),
                    SanitizeCacheField(kv.Value.GameMode),
                    SanitizeCacheField(kv.Value.SectorPath)));
                File.WriteAllLines(cachePath, lines);
            }
            catch { }
        }

        private static string SanitizeCacheField(string value) =>
            (value ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        public WorldInfo CreateWorldInfoFromSandbox(string sandboxSbcPath)
        {
            if (string.IsNullOrWhiteSpace(sandboxSbcPath) || !File.Exists(sandboxSbcPath))
                throw new FileNotFoundException("Sandbox.sbc not found.", sandboxSbcPath);

            SeKernelHost.Initialize();
            var dir = Path.GetDirectoryName(sandboxSbcPath);
            var sectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbs");
            var binSectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbsB5");
            if (!File.Exists(sectorPath) && !File.Exists(binSectorPath))
                throw new FileNotFoundException("SANDBOX_0_0_0_.sbs(.sbsB5) not found in world folder.");

            string name = Path.GetFileName(dir);
            string gameMode = "Survival";
            if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Checkpoint>(sandboxSbcPath, out var cp, out _, out _))
            {
                if (!string.IsNullOrWhiteSpace(cp.SessionName))
                    name = cp.SessionName;
                gameMode = cp.Settings?.GameMode.ToString() ?? "Survival";
            }

            return new WorldInfo
            {
                Name = name,
                DirectoryPath = dir,
                SandboxPath = sandboxSbcPath,
                SectorPath = File.Exists(sectorPath) ? sectorPath : binSectorPath,
                LastSavedUtc = File.GetLastWriteTimeUtc(sandboxSbcPath),
                GameMode = gameMode
            };
        }

        public Task<List<EntitySummary>> LoadWorldAsync(WorldInfo world, IProgress<string> progress = null, CancellationToken ct = default)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));

            return Task.Run(() =>
            {
                progress?.Report("Initializing Space Engineers kernel...");
                SeKernelHost.Initialize();
                try { SeKernelHost.LoadDefinitions(); } catch { }
                ct.ThrowIfCancellationRequested();

                progress?.Report($"Reading {Path.GetFileName(world.SandboxPath)}...");
                if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Checkpoint>(world.SandboxPath, out var cp, out _, out var cpError))
                    throw new InvalidOperationException($"Failed to load checkpoint: {world.SandboxPath}" + (string.IsNullOrEmpty(cpError) ? string.Empty : $" ({cpError})"));

                ct.ThrowIfCancellationRequested();
                progress?.Report($"Reading sector {Path.GetFileName(world.SectorPath)}...");
                if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Sector>(world.SectorPath, out var sector, out _, out var sectorError))
                    throw new InvalidOperationException($"Failed to load sector: {world.SectorPath}" + (string.IsNullOrEmpty(sectorError) ? string.Empty : $" ({sectorError})"));

                if ((sector?.SectorObjects == null || sector.SectorObjects.Count == 0) &&
                    world.SectorPath.EndsWith(".sbs", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(world.SectorPath))
                {
                    if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Sector>(world.SectorPath, out var xmlSector, out _, out _, specificExtension: true) &&
                        xmlSector?.SectorObjects != null && xmlSector.SectorObjects.Count > 0)
                    {
                        sector = xmlSector;
                    }
                }

                _checkpoint = cp;
                _sector = sector;
                ActiveWorld = world;
                IsModified = false;
                _undoManager.Clear();

                // Locate player position for distance calculations
                var controlled = cp.ControlledObject;
                PlayerPosition = Vector3D.Zero;
                var firstChar = sector.SectorObjects?.OfType<MyObjectBuilder_Character>().FirstOrDefault();
                if (firstChar?.PositionAndOrientation != null)
                    PlayerPosition = firstChar.PositionAndOrientation.Value.Position;

                progress?.Report("Indexing entities...");
                return BuildEntitySummaries();
            }, ct);
        }

        public List<EntitySummary> GetEntitySummaries()
        {
            return IsWorldLoaded ? BuildEntitySummaries() : new List<EntitySummary>();
        }

        private List<EntitySummary> BuildEntitySummaries()
        {
            var objects = _sector?.SectorObjects;
            if (objects == null)
                return new List<EntitySummary>();

            return objects
                .Where(e => e != null)
                .AsParallel()
                .AsOrdered()
                .Select(CreateSummary)
                .ToList();
        }

        private EntitySummary CreateSummary(MyObjectBuilder_EntityBase entity)
        {
            var pos = entity.PositionAndOrientation.HasValue
                ? (Vector3D)entity.PositionAndOrientation.Value.Position
                : Vector3D.Zero;

            var summary = new EntitySummary
            {
                EntityId = entity.EntityId,
                Position = pos,
                PlayerDistance = Vector3D.Distance(pos, PlayerPosition),
                DisplayName = string.IsNullOrWhiteSpace(entity.Name) ? entity.EntityId.ToString() : entity.Name,
                GpsTag = GpsCoordinate.Format(string.IsNullOrWhiteSpace(entity.Name) ? $"Entity_{entity.EntityId}" : entity.Name, pos)
            };

            if (entity is MyObjectBuilder_CubeGrid grid)
            {
                summary.Kind = grid.IsStatic
                    ? EntityKind.Station
                    : (grid.GridSizeEnum == MyCubeSize.Large ? EntityKind.LargeGrid : EntityKind.SmallGrid);
                summary.DisplayName = string.IsNullOrWhiteSpace(grid.DisplayName) ? summary.DisplayName : grid.DisplayName;
                summary.BlockCount = grid.CubeBlocks?.Count ?? 0;
                summary.Description = $"{grid.GridSizeEnum} ({summary.BlockCount:#,##0} blocks)";
                summary.LinearVelocity = ((Vector3)grid.LinearVelocity).Length();
                summary.GpsTag = GpsCoordinate.Format(summary.DisplayName, pos);
            }
            else if (entity is MyObjectBuilder_Planet planet)
            {
                summary.Kind = EntityKind.Planet;
                summary.DisplayName = string.IsNullOrWhiteSpace(planet.StorageName) ? summary.DisplayName : planet.StorageName;
                summary.Description = $"Radius {planet.Radius:N0} m";
                summary.GpsTag = GpsCoordinate.Format(summary.DisplayName, pos);
            }
            else if (entity is MyObjectBuilder_VoxelMap voxel)
            {
                summary.Kind = EntityKind.Voxel;
                summary.DisplayName = string.IsNullOrWhiteSpace(voxel.StorageName) ? summary.DisplayName : voxel.StorageName;
                summary.Description = "Asteroid / Voxel";
            }
            else if (entity is MyObjectBuilder_Character character)
            {
                summary.Kind = EntityKind.Character;
                summary.DisplayName = string.IsNullOrWhiteSpace(character.DisplayName) ? "Player" : character.DisplayName;
                summary.Description = "Character";
            }
            else if (entity is MyObjectBuilder_FloatingObject floating)
            {
                summary.Kind = EntityKind.FloatingObject;
                summary.DisplayName = floating.Item?.PhysicalContent?.SubtypeName ?? "Floating Item";
                summary.Description = $"x{floating.Item?.Amount}";
            }
            else if (entity.TypeId.ToString().Contains("InventoryBag"))
            {
                summary.Kind = EntityKind.InventoryBag;
                summary.Description = "Inventory Bag";
            }
            else if (entity is MyObjectBuilder_Meteor)
            {
                summary.Kind = EntityKind.Meteor;
                summary.Description = "Meteor";
            }
            else
            {
                summary.Kind = EntityKind.Unknown;
                summary.Description = entity.TypeId.ToString();
            }

            return summary;
        }

        public Task SaveWorldAsync(IProgress<string> progress = null, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("No world is loaded.");

            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report("Saving Sandbox.sbc...");
                SpaceEngineersApi.WriteSpaceEngineersFile(_checkpoint, ActiveWorld.SandboxPath);

                ct.ThrowIfCancellationRequested();
                progress?.Report("Saving sector...");
                SpaceEngineersApi.WriteSpaceEngineersFile(_sector, ActiveWorld.SectorPath);

                IsModified = false;
                progress?.Report("World saved.");
            }, ct);
        }

        public Task<GridInspection> InspectGridAsync(long entityId, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var grid = FindGrid(entityId);
                if (grid == null)
                    return null;

                var result = new GridInspection
                {
                    EntityId = grid.EntityId,
                    DisplayName = string.IsNullOrWhiteSpace(grid.DisplayName) ? grid.EntityId.ToString() : grid.DisplayName,
                    BlockCount = grid.CubeBlocks?.Count ?? 0,
                    IsStatic = grid.IsStatic,
                    GridSize = grid.GridSizeEnum.ToString()
                };

                if (grid.CubeBlocks != null)
                {
                    foreach (var b in grid.CubeBlocks)
                    {
                        var def = SpaceEngineersApi.GetCubeDefinition(b.TypeId, grid.GridSizeEnum, b.SubtypeName);
                        int pcu = def?.PCU ?? 1;
                        result.TotalPcu += pcu;
                        if (b.IntegrityPercent < 0.9999f) result.DamagedCount++;
                        if (b.BuildPercent < 0.9999f) result.IncompleteCount++;

                        string iconFull = ResolveIconPath(def?.Icons);
                        var rgb = SeHsvToRgb(b.ColorMaskHSV);

                        result.Cubes.Add(new CubeSummary
                        {
                            EntityId = b.EntityId,
                            TypeId = b.TypeId.ToString(),
                            SubtypeName = b.SubtypeName,
                            FriendlyName = ResolveFriendlyName(def?.DisplayNameText, b.SubtypeName, b.TypeId.ToString()),
                            BuildPercent = Math.Round(b.BuildPercent * 100.0, 2),
                            Pcu = pcu,
                            OwnerId = b.Owner,
                            BuiltById = b.BuiltBy,
                            Min = b.Min,
                            SkinSubtypeId = b.SkinSubtypeId,
                            IconPath = iconFull,
                            ColorR = rgb.R,
                            ColorG = rgb.G,
                            ColorB = rgb.B
                        });
                    }
                }

                return result;
            }, ct);
        }

        public Task<GridMeshData> BuildGridMeshDataAsync(long entityId, CancellationToken ct = default) =>
            BuildGridMeshDataAsync(entityId, GridPreviewMode.SmartHybrid, 250000, ct);

        public Task<GridMeshData> BuildGridMeshDataAsync(long entityId, GridPreviewMode mode, int maxTriangles = 250000, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var grid = FindGrid(entityId);
                if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
                    return new GridMeshData();

                SeKernelHost.LoadDefinitions();

                var mesh = new GridMeshData { TotalBlocks = grid.CubeBlocks.Count };
                float cellSize = grid.GridSizeEnum == MyCubeSize.Large ? 2.5f : 0.5f;

                var opaqueOccupied = new HashSet<Vector3I>();
                var blockEntries = new List<(MyObjectBuilder_CubeBlock Block, Sandbox.Definitions.MyCubeBlockDefinition Def, Matrix Orientation, Vector3I AbsSize, bool IsOpaqueCube)>(grid.CubeBlocks.Count);

                int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
                int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;

                foreach (var b in grid.CubeBlocks)
                {
                    ct.ThrowIfCancellationRequested();
                    var def = SpaceEngineersApi.GetCubeDefinition(b.TypeId, grid.GridSizeEnum, b.SubtypeName);
                    MyBlockOrientation orient = b.BlockOrientation;
                    orient.GetMatrix(out Matrix rotMatrix);

                    var rawSize = def?.Size ?? Vector3I.One;
                    Vector3I.TransformNormal(ref rawSize, ref rotMatrix, out var rotated);
                    var absSize = new Vector3I(Math.Max(1, Math.Abs(rotated.X)), Math.Max(1, Math.Abs(rotated.Y)), Math.Max(1, Math.Abs(rotated.Z)));
                    bool isOpaque = IsFullArmorCube(def);
                    blockEntries.Add((b, def, rotMatrix, absSize, isOpaque));

                    var bMin = (Vector3I)b.Min;
                    var bMax = bMin + absSize - Vector3I.One;
                    if (bMin.X < minX) minX = bMin.X;
                    if (bMin.Y < minY) minY = bMin.Y;
                    if (bMin.Z < minZ) minZ = bMin.Z;
                    if (bMax.X > maxX) maxX = bMax.X;
                    if (bMax.Y > maxY) maxY = bMax.Y;
                    if (bMax.Z > maxZ) maxZ = bMax.Z;

                    if (isOpaque)
                    {
                        for (int x = bMin.X; x <= bMax.X; x++)
                            for (int y = bMin.Y; y <= bMax.Y; y++)
                                for (int z = bMin.Z; z <= bMax.Z; z++)
                                    opaqueOccupied.Add(new Vector3I(x, y, z));
                    }
                }

                var center = new Vector3((minX + maxX) * 0.5f * cellSize, (minY + maxY) * 0.5f * cellSize, (minZ + maxZ) * 0.5f * cellSize);
                mesh.BoundsX = (maxX - minX + 1) * cellSize;
                mesh.BoundsY = (maxY - minY + 1) * cellSize;
                mesh.BoundsZ = (maxZ - minZ + 1) * cellSize;

                var bucketMap = new Dictionary<int, GridMeshBucket>();
                float half = cellSize * 0.5f;

                foreach (var entry in blockEntries)
                {
                    ct.ThrowIfCancellationRequested();
                    var b = entry.Block;
                    var def = entry.Def;
                    var bMin = (Vector3I)b.Min;

                    var rgb = SeHsvToRgb(b.ColorMaskHSV);
                    int colorKey = (rgb.R << 16) | (rgb.G << 8) | rgb.B;
                    if (!bucketMap.TryGetValue(colorKey, out var bucket))
                    {
                        bucket = new GridMeshBucket { R = rgb.R, G = rgb.G, B = rgb.B };
                        bucketMap[colorKey] = bucket;
                    }

                    bool useMwm = mode != GridPreviewMode.FastCubes &&
                                  !(mode == GridPreviewMode.SmartHybrid && entry.IsOpaqueCube);

                    bool enclosed = useMwm && IsCompletelyEnclosed(opaqueOccupied, bMin, entry.AbsSize);
                    if (enclosed)
                        continue;

                    CachedMwmMesh mwm = null;
                    if (useMwm)
                    {
                        var modelPath = ResolveBlockModelPath(def);
                        if (!string.IsNullOrWhiteSpace(modelPath))
                        {
                            mwm = SeMwmMeshCache.GetOrLoad(modelPath);
                            if (mwm != null && mode == GridPreviewMode.SmartHybrid && mesh.RenderedTriangles + mwm.TriangleCount > maxTriangles)
                            {
                                mesh.UsedFallbackHull = true;
                                mwm = null;
                            }
                        }
                    }

                    if (mwm != null)
                    {
                        var blockCenter = new Vector3(
                            (bMin.X + (entry.AbsSize.X - 1) * 0.5f) * cellSize - center.X,
                            (bMin.Y + (entry.AbsSize.Y - 1) * 0.5f) * cellSize - center.Y,
                            (bMin.Z + (entry.AbsSize.Z - 1) * 0.5f) * cellSize - center.Z);

                        int baseIdx = bucket.Positions.Count;
                        var rot = entry.Orientation;
                        for (int i = 0; i < mwm.Positions.Length; i++)
                        {
                            var v = Vector3.Transform(mwm.Positions[i], rot) + blockCenter;
                            bucket.Positions.Add(new MeshPoint3(v.X, v.Y, v.Z));
                        }
                        for (int i = 0; i < mwm.Indices.Length; i++)
                            bucket.TriangleIndices.Add(baseIdx + mwm.Indices[i]);

                        mesh.RenderedTriangles += mwm.TriangleCount;
                        mesh.RenderedFaces += mwm.TriangleCount;
                    }
                    else
                    {
                        var bMax = bMin + entry.AbsSize - Vector3I.One;
                        for (int x = bMin.X; x <= bMax.X; x++)
                        {
                            for (int y = bMin.Y; y <= bMax.Y; y++)
                            {
                                for (int z = bMin.Z; z <= bMax.Z; z++)
                                {
                                    float cx = x * cellSize - center.X;
                                    float cy = y * cellSize - center.Y;
                                    float cz = z * cellSize - center.Z;
                                    if (!opaqueOccupied.Contains(new Vector3I(x + 1, y, z))) AddBucketQuad(bucket, mesh, cx + half, cy, cz, 1, 0, 0, half);
                                    if (!opaqueOccupied.Contains(new Vector3I(x - 1, y, z))) AddBucketQuad(bucket, mesh, cx - half, cy, cz, -1, 0, 0, half);
                                    if (!opaqueOccupied.Contains(new Vector3I(x, y + 1, z))) AddBucketQuad(bucket, mesh, cx, cy + half, cz, 0, 1, 0, half);
                                    if (!opaqueOccupied.Contains(new Vector3I(x, y - 1, z))) AddBucketQuad(bucket, mesh, cx, cy - half, cz, 0, -1, 0, half);
                                    if (!opaqueOccupied.Contains(new Vector3I(x, y, z + 1))) AddBucketQuad(bucket, mesh, cx, cy, cz + half, 0, 0, 1, half);
                                    if (!opaqueOccupied.Contains(new Vector3I(x, y, z - 1))) AddBucketQuad(bucket, mesh, cx, cy, cz - half, 0, 0, -1, half);
                                }
                            }
                        }
                    }
                }

                mesh.Buckets.AddRange(bucketMap.Values.Where(bk => bk.TriangleIndices.Count > 0));
                return mesh;
            }, ct);
        }

        public Task<GridMeshData> BuildPlanetMeshDataAsync(long entityId, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var planet = FindEntity(entityId) as MyObjectBuilder_Planet;
                if (planet == null)
                    return new GridMeshData();

                const int steps = 28;
                const float displayRadius = 55f;
                const float heightScale = 0.10f;

                var palette = GetPlanetPalette(planet.PlanetGenerator);
                var buckets = new GridMeshBucket[palette.Length];
                for (int i = 0; i < palette.Length; i++)
                    buckets[i] = new GridMeshBucket { R = palette[i].R, G = palette[i].G, B = palette[i].B };

                var mesh = new GridMeshData
                {
                    BoundsX = displayRadius * 2.1,
                    BoundsY = displayRadius * 2.1,
                    BoundsZ = displayRadius * 2.1
                };

                var faces = new (string Name, Vector3 Normal, Vector3 AxisU, Vector3 AxisV)[]
                {
                    ("front", Vector3.Forward,  Vector3.Right,    Vector3.Up),
                    ("back",  Vector3.Backward, Vector3.Left,     Vector3.Up),
                    ("left",  Vector3.Left,     Vector3.Forward,  Vector3.Up),
                    ("right", Vector3.Right,    Vector3.Backward, Vector3.Up),
                    ("up",    Vector3.Up,       Vector3.Right,    Vector3.Forward),
                    ("down",  Vector3.Down,     Vector3.Right,    Vector3.Backward)
                };

                string genDir = null;
                if (!string.IsNullOrWhiteSpace(planet.PlanetGenerator) && !string.IsNullOrWhiteSpace(SeKernelHost.ContentPath))
                {
                    var root = Path.GetFullPath(Path.Combine(SeKernelHost.ContentPath, "Data", "PlanetDataFiles"));
                    var candidate = Path.GetFullPath(Path.Combine(root, planet.PlanetGenerator));
                    if (candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase) && Directory.Exists(candidate))
                        genDir = candidate;
                }

                var gridVerts = new Vector3[steps + 1, steps + 1];
                var gridHeights = new float[steps + 1, steps + 1];

                foreach (var face in faces)
                {
                    ct.ThrowIfCancellationRequested();
                    System.Drawing.Bitmap bmp = null;
                    try
                    {
                        if (genDir != null)
                        {
                            var pngPath = Path.Combine(genDir, face.Name + ".png");
                            if (File.Exists(pngPath))
                                bmp = new System.Drawing.Bitmap(pngPath);
                        }

                        int bw = bmp?.Width ?? 0;
                        int bh = bmp?.Height ?? 0;

                        for (int iv = 0; iv <= steps; iv++)
                        {
                            float vFrac = (float)iv / steps;
                            float vCoord = vFrac * 2f - 1f;
                            for (int iu = 0; iu <= steps; iu++)
                            {
                                float uFrac = (float)iu / steps;
                                float uCoord = uFrac * 2f - 1f;

                                Vector3 dir = Vector3.Normalize(face.Normal + face.AxisU * uCoord + face.AxisV * vCoord);
                                float hVal = 0.5f;
                                if (bmp != null && bw > 1 && bh > 1)
                                {
                                    int px = Math.Min(bw - 1, Math.Max(0, (int)(uFrac * (bw - 1))));
                                    int py = Math.Min(bh - 1, Math.Max(0, (int)((1f - vFrac) * (bh - 1))));
                                    hVal = bmp.GetPixel(px, py).R / 255f;
                                }
                                else
                                {
                                    // Smooth procedural fallback variation for custom/modded planets
                                    hVal = 0.5f + 0.25f * (float)(Math.Sin(dir.X * 5.0) * Math.Cos(dir.Y * 5.0) * Math.Sin(dir.Z * 5.0));
                                }

                                gridHeights[iu, iv] = hVal;
                                gridVerts[iu, iv] = dir * (displayRadius * (1f + heightScale * (hVal - 0.5f)));
                            }
                        }
                    }
                    finally
                    {
                        bmp?.Dispose();
                    }

                    bool outward = Vector3.Dot(Vector3.Cross(face.AxisU, face.AxisV), face.Normal) > 0f;
                    for (int iv = 0; iv < steps; iv++)
                    {
                        for (int iu = 0; iu < steps; iu++)
                        {
                            float avgH = (gridHeights[iu, iv] + gridHeights[iu + 1, iv] + gridHeights[iu + 1, iv + 1] + gridHeights[iu, iv + 1]) * 0.25f;
                            int band = Math.Min(buckets.Length - 1, Math.Max(0, (int)(avgH * buckets.Length)));
                            var bucket = buckets[band];

                            var v00 = gridVerts[iu, iv];
                            var v10 = gridVerts[iu + 1, iv];
                            var v11 = gridVerts[iu + 1, iv + 1];
                            var v01 = gridVerts[iu, iv + 1];

                            int idx = bucket.Positions.Count;
                            bucket.Positions.Add(new MeshPoint3(v00.X, v00.Y, v00.Z));
                            bucket.Positions.Add(new MeshPoint3(v10.X, v10.Y, v10.Z));
                            bucket.Positions.Add(new MeshPoint3(v11.X, v11.Y, v11.Z));
                            bucket.Positions.Add(new MeshPoint3(v01.X, v01.Y, v01.Z));

                            // Guarantee CCW outward winding on all 6 cube-sphere faces
                            if (outward)
                            {
                                bucket.TriangleIndices.Add(idx);
                                bucket.TriangleIndices.Add(idx + 1);
                                bucket.TriangleIndices.Add(idx + 2);
                                bucket.TriangleIndices.Add(idx);
                                bucket.TriangleIndices.Add(idx + 2);
                                bucket.TriangleIndices.Add(idx + 3);
                            }
                            else
                            {
                                bucket.TriangleIndices.Add(idx);
                                bucket.TriangleIndices.Add(idx + 2);
                                bucket.TriangleIndices.Add(idx + 1);
                                bucket.TriangleIndices.Add(idx);
                                bucket.TriangleIndices.Add(idx + 3);
                                bucket.TriangleIndices.Add(idx + 2);
                            }

                            mesh.RenderedTriangles += 2;
                            mesh.RenderedFaces += 2;
                        }
                    }
                }

                mesh.Buckets.AddRange(buckets.Where(b => b.TriangleIndices.Count > 0));
                return mesh;
            }, ct);
        }

        private static (byte R, byte G, byte B)[] GetPlanetPalette(string generator)
        {
            var g = generator ?? string.Empty;
            if (g.IndexOf("Mars", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (112, 45, 28), (146, 62, 36), (176, 86, 48), (196, 118, 72), (218, 165, 128), (235, 224, 214) };
            if (g.IndexOf("Pertam", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (118, 86, 56), (156, 118, 74), (194, 152, 98), (214, 178, 120), (172, 146, 112), (222, 204, 174) };
            if (g.IndexOf("Alien", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (42, 72, 88), (64, 108, 92), (108, 74, 118), (146, 98, 134), (182, 138, 112), (218, 206, 222) };
            if (g.IndexOf("Triton", StringComparison.OrdinalIgnoreCase) >= 0 || g.IndexOf("Europa", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (72, 104, 138), (112, 148, 182), (158, 188, 212), (196, 216, 232), (224, 236, 245), (242, 248, 252) };
            if (g.IndexOf("Titan", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (92, 102, 78), (132, 138, 96), (168, 158, 108), (194, 174, 122), (210, 194, 156), (228, 220, 198) };
            if (g.IndexOf("Moon", StringComparison.OrdinalIgnoreCase) >= 0)
                return new (byte, byte, byte)[] { (82, 86, 92), (108, 112, 118), (136, 140, 146), (164, 168, 174), (192, 196, 200), (218, 220, 224) };
            // EarthLike / default
            return new (byte, byte, byte)[] { (34, 86, 148), (62, 122, 92), (88, 142, 76), (132, 126, 96), (162, 156, 146), (236, 240, 245) };
        }

        private static bool IsFullArmorCube(Sandbox.Definitions.MyCubeBlockDefinition def)
        {
            return def != null &&
                   def.Size == Vector3I.One &&
                   def.CubeDefinition != null &&
                   def.CubeDefinition.CubeTopology == MyCubeTopology.Box;
        }

        private static string ResolveBlockModelPath(Sandbox.Definitions.MyCubeBlockDefinition def)
        {
            if (def == null)
                return null;
            if (!string.IsNullOrWhiteSpace(def.Model))
                return def.Model;
            if (def.BuildProgressModels != null && def.BuildProgressModels.Length > 0)
                return def.BuildProgressModels[def.BuildProgressModels.Length - 1]?.File;
            return null;
        }

        private static bool IsCompletelyEnclosed(HashSet<Vector3I> occupied, Vector3I bMin, Vector3I absSize)
        {
            var bMax = bMin + absSize - Vector3I.One;
            for (int x = bMin.X; x <= bMax.X; x++)
            {
                for (int y = bMin.Y; y <= bMax.Y; y++)
                {
                    if (!occupied.Contains(new Vector3I(x, y, bMin.Z - 1)) ||
                        !occupied.Contains(new Vector3I(x, y, bMax.Z + 1)))
                        return false;
                }
            }
            for (int x = bMin.X; x <= bMax.X; x++)
            {
                for (int z = bMin.Z; z <= bMax.Z; z++)
                {
                    if (!occupied.Contains(new Vector3I(x, bMin.Y - 1, z)) ||
                        !occupied.Contains(new Vector3I(x, bMax.Y + 1, z)))
                        return false;
                }
            }
            for (int y = bMin.Y; y <= bMax.Y; y++)
            {
                for (int z = bMin.Z; z <= bMax.Z; z++)
                {
                    if (!occupied.Contains(new Vector3I(bMin.X - 1, y, z)) ||
                        !occupied.Contains(new Vector3I(bMax.X + 1, y, z)))
                        return false;
                }
            }
            return true;
        }

        private static void AddBucketQuad(GridMeshBucket bucket, GridMeshData mesh, float x, float y, float z, int nx, int ny, int nz, float h)
        {
            int idx = bucket.Positions.Count;
            if (nx > 0)
            {
                bucket.Positions.Add(new MeshPoint3(x, y - h, z + h));
                bucket.Positions.Add(new MeshPoint3(x, y - h, z - h));
                bucket.Positions.Add(new MeshPoint3(x, y + h, z - h));
                bucket.Positions.Add(new MeshPoint3(x, y + h, z + h));
            }
            else if (nx < 0)
            {
                bucket.Positions.Add(new MeshPoint3(x, y - h, z - h));
                bucket.Positions.Add(new MeshPoint3(x, y - h, z + h));
                bucket.Positions.Add(new MeshPoint3(x, y + h, z + h));
                bucket.Positions.Add(new MeshPoint3(x, y + h, z - h));
            }
            else if (ny > 0)
            {
                bucket.Positions.Add(new MeshPoint3(x - h, y, z + h));
                bucket.Positions.Add(new MeshPoint3(x + h, y, z + h));
                bucket.Positions.Add(new MeshPoint3(x + h, y, z - h));
                bucket.Positions.Add(new MeshPoint3(x - h, y, z - h));
            }
            else if (ny < 0)
            {
                bucket.Positions.Add(new MeshPoint3(x - h, y, z - h));
                bucket.Positions.Add(new MeshPoint3(x + h, y, z - h));
                bucket.Positions.Add(new MeshPoint3(x + h, y, z + h));
                bucket.Positions.Add(new MeshPoint3(x - h, y, z + h));
            }
            else if (nz > 0)
            {
                bucket.Positions.Add(new MeshPoint3(x - h, y - h, z));
                bucket.Positions.Add(new MeshPoint3(x + h, y - h, z));
                bucket.Positions.Add(new MeshPoint3(x + h, y + h, z));
                bucket.Positions.Add(new MeshPoint3(x - h, y + h, z));
            }
            else
            {
                bucket.Positions.Add(new MeshPoint3(x + h, y - h, z));
                bucket.Positions.Add(new MeshPoint3(x - h, y - h, z));
                bucket.Positions.Add(new MeshPoint3(x - h, y + h, z));
                bucket.Positions.Add(new MeshPoint3(x + h, y + h, z));
            }

            bucket.TriangleIndices.Add(idx);
            bucket.TriangleIndices.Add(idx + 1);
            bucket.TriangleIndices.Add(idx + 2);
            bucket.TriangleIndices.Add(idx);
            bucket.TriangleIndices.Add(idx + 2);
            bucket.TriangleIndices.Add(idx + 3);
            mesh.RenderedFaces++;
            mesh.RenderedTriangles += 2;
        }

        public int RepairGrid(long entityId)
        {
            var grid = FindGrid(entityId);
            if (grid?.CubeBlocks == null) return 0;

            int count = 0;
            foreach (var block in grid.CubeBlocks)
            {
                if (block.IntegrityPercent < 1f || block.BuildPercent < 1f)
                {
                    block.IntegrityPercent = 1f;
                    block.BuildPercent = 1f;
                    count++;
                }
            }

            if (count > 0) IsModified = true;
            return count;
        }

        public bool ResetGridVelocity(long entityId)
        {
            var grid = FindGrid(entityId);
            if (grid == null) return false;

            var prevLin = grid.LinearVelocity;
            var prevAng = grid.AngularVelocity;
            grid.LinearVelocity = Vector3.Zero;
            grid.AngularVelocity = Vector3.Zero;
            _undoManager.Execute(new DelegateUndoAction(
                $"Reset velocity of {grid.DisplayName}",
                () => { grid.LinearVelocity = Vector3.Zero; grid.AngularVelocity = Vector3.Zero; },
                () => { grid.LinearVelocity = prevLin; grid.AngularVelocity = prevAng; }));
            IsModified = true;
            return true;
        }

        public int DeleteEntities(IEnumerable<long> entityIds)
        {
            if (_sector?.SectorObjects == null || entityIds == null) return 0;

            var idSet = new HashSet<long>(entityIds);
            var removed = _sector.SectorObjects.Where(e => idSet.Contains(e.EntityId)).ToList();
            if (removed.Count == 0) return 0;

            foreach (var e in removed)
                _sector.SectorObjects.Remove(e);

            _undoManager.Execute(new DelegateUndoAction(
                $"Delete {removed.Count} entity(s)",
                () => { foreach (var e in removed) _sector.SectorObjects.Remove(e); },
                () => { foreach (var e in removed) _sector.SectorObjects.Add(e); }));

            IsModified = true;
            return removed.Count;
        }

        public bool Undo()
        {
            if (!_undoManager.Undo()) return false;
            IsModified = true;
            return true;
        }

        public bool Redo()
        {
            if (!_undoManager.Redo()) return false;
            IsModified = true;
            return true;
        }

        public Task<List<BlueprintEntry>> ScanBlueprintsAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                SeKernelHost.Initialize();
                ct.ThrowIfCancellationRequested();
                var bpRoot = Path.Combine(SeKernelHost.UserDataPath, "Blueprints");
                return BlueprintLibraryService.ScanBlueprints(bpRoot);
            }, ct);
        }

        public int ImportBlueprintNearPlayer(string bpFilePath, double offsetZ = -50)
        {
            return ImportBlueprint(bpFilePath, PlayerPosition + new Vector3D(0, 0, offsetZ));
        }

        public int ImportBlueprint(string bpFilePath, Vector3D position)
        {
            if (!IsWorldLoaded || string.IsNullOrWhiteSpace(bpFilePath)) return 0;

            var grids = BlueprintLibraryService.CloneGridsAtPosition(bpFilePath, position);
            if (grids.Count == 0) return 0;

            _undoManager.Execute(new DelegateUndoAction(
                $"Import blueprint ({grids.Count} grid(s))",
                () => { foreach (var g in grids) _sector.SectorObjects.Add(g); },
                () => { foreach (var g in grids) _sector.SectorObjects.Remove(g); }));

            IsModified = true;
            return grids.Count;
        }

        public MyObjectBuilder_CubeGrid FindGrid(long entityId)
        {
            return _sector?.SectorObjects?.OfType<MyObjectBuilder_CubeGrid>().FirstOrDefault(g => g.EntityId == entityId);
        }

        public MyObjectBuilder_EntityBase FindEntity(long entityId)
        {
            return _sector?.SectorObjects?.FirstOrDefault(e => e != null && e.EntityId == entityId);
        }

        public EntityDetail GetEntityDetail(long entityId)
        {
            var entity = FindEntity(entityId);
            if (entity == null) return null;

            var summary = CreateSummary(entity);
            var pos = entity.PositionAndOrientation.HasValue
                ? (Vector3D)entity.PositionAndOrientation.Value.Position
                : Vector3D.Zero;

            var detail = new EntityDetail
            {
                EntityId = entity.EntityId,
                Kind = summary.Kind,
                DisplayName = summary.DisplayName,
                PosX = Math.Round(pos.X, 3),
                PosY = Math.Round(pos.Y, 3),
                PosZ = Math.Round(pos.Z, 3),
                GpsTag = summary.GpsTag
            };

            if (entity is MyObjectBuilder_Planet planet)
            {
                detail.PlanetGenerator = planet.PlanetGenerator;
                detail.PlanetRadius = planet.Radius;
                detail.PlanetSeed = planet.Seed;
                detail.PlanetGravity = planet.SurfaceGravity;
                detail.PlanetHasAtmosphere = planet.HasAtmosphere;
                detail.PlanetOxygenDensity = planet.AtmosphereRadius;
            }
            else if (entity is MyObjectBuilder_VoxelMap voxel)
            {
                detail.VoxelStorageName = voxel.StorageName;
                if (!string.IsNullOrEmpty(ActiveWorld?.DirectoryPath) && !string.IsNullOrEmpty(voxel.StorageName))
                {
                    var vx2 = Path.Combine(ActiveWorld.DirectoryPath, voxel.StorageName + ".vx2");
                    detail.VoxelFilePath = vx2;
                    if (File.Exists(vx2))
                        detail.VoxelFileSizeBytes = new FileInfo(vx2).Length;
                }
            }
            else if (entity is MyObjectBuilder_Character character)
            {
                detail.CharacterHealth = character.Health ?? 1f;
                detail.CharacterEnergy = character.Battery?.CurrentCapacity ?? 1f;
                detail.CharacterOxygen = character.OxygenLevel;
                detail.CharacterHydrogen = character.EnvironmentOxygenLevel;
                if (character.Inventory?.Items != null)
                {
                    SeKernelHost.LoadDefinitions();
                    foreach (var item in character.Inventory.Items)
                    {
                        detail.InventoryItems.Add(CreateInventoryItemSummary(item));
                    }
                }
            }
            else if (entity is MyObjectBuilder_FloatingObject floating)
            {
                SeKernelHost.LoadDefinitions();
                var content = floating.Item?.PhysicalContent;
                var resolved = ResolvePhysicalItem(content);
                detail.FloatingItemType = resolved.TypeId;
                detail.FloatingItemSubtype = resolved.SubtypeName;
                detail.FloatingFriendlyName = resolved.FriendlyName;
                detail.FloatingIconPath = resolved.IconPath;
                detail.FloatingAmount = floating.Item != null ? (decimal)floating.Item.Amount : 0m;
            }
            else if (entity is MyObjectBuilder_Meteor meteor)
            {
                detail.MeteorIntegrity = meteor.Integrity;
                detail.MeteorVelocity = ((Vector3)meteor.LinearVelocity).Length();
            }

            return detail;
        }

        public int GroupMoveEntities(IEnumerable<long> entityIds, double dx, double dy, double dz)
        {
            if (_sector?.SectorObjects == null || entityIds == null) return 0;

            var idSet = new HashSet<long>(entityIds);
            var targets = _sector.SectorObjects.Where(e => e != null && idSet.Contains(e.EntityId)).ToList();
            if (targets.Count == 0) return 0;

            var snapshots = targets.Select(e => (Entity: e, OldPo: e.PositionAndOrientation)).ToList();
            foreach (var item in snapshots)
            {
                var po = item.OldPo ?? new VRage.MyPositionAndOrientation(Vector3D.Zero, Vector3.Forward, Vector3.Up);
                po.Position = new VRage.SerializableVector3D(po.Position.x + dx, po.Position.y + dy, po.Position.z + dz);
                item.Entity.PositionAndOrientation = po;
            }

            _undoManager.Execute(new DelegateUndoAction(
                $"Group move {targets.Count} entity(s)",
                () =>
                {
                    foreach (var item in snapshots)
                    {
                        var po = item.OldPo ?? new VRage.MyPositionAndOrientation(Vector3D.Zero, Vector3.Forward, Vector3.Up);
                        po.Position = new VRage.SerializableVector3D(po.Position.x + dx, po.Position.y + dy, po.Position.z + dz);
                        item.Entity.PositionAndOrientation = po;
                    }
                },
                () =>
                {
                    foreach (var item in snapshots)
                        item.Entity.PositionAndOrientation = item.OldPo;
                }));

            IsModified = true;
            return targets.Count;
        }

        public bool UpdateEntityPosition(long entityId, double x, double y, double z)
        {
            var entity = FindEntity(entityId);
            if (entity == null) return false;

            var oldPo = entity.PositionAndOrientation;
            var newPo = oldPo ?? new VRage.MyPositionAndOrientation(Vector3D.Zero, Vector3.Forward, Vector3.Up);
            newPo.Position = new VRage.SerializableVector3D(x, y, z);

            entity.PositionAndOrientation = newPo;
            _undoManager.Execute(new DelegateUndoAction(
                $"Move {entity.EntityId}",
                () => entity.PositionAndOrientation = newPo,
                () => entity.PositionAndOrientation = oldPo));
            IsModified = true;
            return true;
        }

        public bool PasteGpsPosition(long entityId, string gpsString)
        {
            if (!GpsCoordinate.TryParse(gpsString, out var gps))
                return false;

            return UpdateEntityPosition(entityId, gps.Position.X, gps.Position.Y, gps.Position.Z);
        }

        public bool UpdatePlanetProperties(long entityId, float radius, int seed)
        {
            var planet = FindEntity(entityId) as MyObjectBuilder_Planet;
            if (planet == null) return false;

            float oldRadius = planet.Radius;
            int oldSeed = planet.Seed;
            planet.Radius = radius;
            planet.Seed = seed;

            _undoManager.Execute(new DelegateUndoAction(
                $"Update planet {planet.StorageName}",
                () => { planet.Radius = radius; planet.Seed = seed; },
                () => { planet.Radius = oldRadius; planet.Seed = oldSeed; }));
            IsModified = true;
            return true;
        }

        public bool UpdateCharacterStats(long entityId, float health, float energy, float oxygen)
        {
            var ch = FindEntity(entityId) as MyObjectBuilder_Character;
            if (ch == null) return false;

            ch.Health = health;
            if (ch.Battery != null) ch.Battery.CurrentCapacity = energy;
            ch.OxygenLevel = oxygen;
            IsModified = true;
            return true;
        }

        public bool UpdateFloatingAmount(long entityId, decimal amount)
        {
            var fl = FindEntity(entityId) as MyObjectBuilder_FloatingObject;
            if (fl?.Item == null) return false;

            fl.Item.Amount = (VRage.MyFixedPoint)amount;
            IsModified = true;
            return true;
        }

        // --- World Diagnostics & Cleanup ---

        public Task<DependencyReport> AuditDependenciesAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                if (!IsWorldLoaded) return new DependencyReport();
                SeKernelHost.LoadDefinitions();
                ct.ThrowIfCancellationRequested();
                var grids = _sector.SectorObjects.OfType<MyObjectBuilder_CubeGrid>();
                return DependencyAnalyzer.Analyze(grids);
            }, ct);
        }

        public int StripMissingBlocks()
        {
            if (!IsWorldLoaded) return 0;
            int removed = DependencyAnalyzer.StripMissingBlocks(_sector.SectorObjects.OfType<MyObjectBuilder_CubeGrid>());
            if (removed > 0) IsModified = true;
            return removed;
        }

        public int ClearDlcSkinsAndDowngradeArmor()
        {
            if (!IsWorldLoaded) return 0;
            int changed = DependencyAnalyzer.ClearDlcSkinsAndDowngradeArmor(_sector.SectorObjects.OfType<MyObjectBuilder_CubeGrid>());
            if (changed > 0) IsModified = true;
            return changed;
        }

        public Task<List<TrashCandidate>> FindTrashCandidatesAsync(TrashCleanRules rules, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                if (!IsWorldLoaded) return new List<TrashCandidate>();
                ct.ThrowIfCancellationRequested();
                var players = _sector.SectorObjects
                    .OfType<MyObjectBuilder_Character>()
                    .Where(c => c.PositionAndOrientation.HasValue)
                    .Select(c => (Vector3D)c.PositionAndOrientation.Value.Position)
                    .ToList();
                return WorldCleanerService.FindCandidates(_sector.SectorObjects, players, rules ?? new TrashCleanRules());
            }, ct);
        }

        public int ApplyTrashCleanup(IEnumerable<TrashCandidate> candidates)
        {
            if (!IsWorldLoaded || candidates == null) return 0;
            int removed = WorldCleanerService.ApplyCleanup(_sector.SectorObjects, candidates);
            if (removed > 0) IsModified = true;
            return removed;
        }

        public Task<WorldResourceSummary> BuildResourceReportAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var report = new WorldResourceSummary
                {
                    WorldName = ActiveWorld?.Name ?? "Unknown",
                    GameMode = ActiveWorld?.GameMode ?? "Unknown"
                };
                if (!IsWorldLoaded) return report;

                SeKernelHost.LoadDefinitions();
                var dict = new Dictionary<string, WorldComponentSummary>(StringComparer.OrdinalIgnoreCase);

                foreach (var entity in _sector.SectorObjects)
                {
                    if (entity == null) continue;
                    ct.ThrowIfCancellationRequested();
                    report.TotalEntities++;

                    if (entity is MyObjectBuilder_CubeGrid grid)
                    {
                        report.GridCount++;
                        if (grid.CubeBlocks == null) continue;
                        foreach (var b in grid.CubeBlocks)
                        {
                            report.TotalBlocks++;
                            if (b.IntegrityPercent < 0.9999f) report.DamagedBlocks++;

                            var def = SpaceEngineersApi.GetCubeDefinition(b.TypeId, grid.GridSizeEnum, b.SubtypeName);
                            int pcu = def?.PCU ?? 1;
                            float mass = def?.Mass ?? 0f;
                            double buildTime = (def != null && def.IntegrityPointsPerSec > 0f) ? def.MaxIntegrity / def.IntegrityPointsPerSec : 0.0;
                            report.TotalPcu += pcu;
                            report.TotalBuildTimeSeconds += buildTime;

                            string key = $"{grid.GridSizeEnum}:{b.TypeId}:{b.SubtypeName}";
                            if (!dict.TryGetValue(key, out var item))
                            {
                                item = new WorldComponentSummary
                                {
                                    TypeId = b.TypeId.ToString(),
                                    SubtypeName = b.SubtypeName ?? b.TypeId.ToString(),
                                    FriendlyName = ResolveFriendlyName(def?.DisplayNameText, b.SubtypeName, b.TypeId.ToString()),
                                    IconPath = ResolveIconPath(def?.Icons)
                                };
                                dict[key] = item;
                            }
                            item.Count++;
                            item.TotalPcu += pcu;
                            item.TotalMassKg += mass;
                            item.BuildTimeSeconds += buildTime;
                        }
                    }
                    else if (entity is MyObjectBuilder_Planet) report.PlanetCount++;
                    else if (entity is MyObjectBuilder_VoxelMap) report.VoxelCount++;
                    else if (entity is MyObjectBuilder_Character) report.CharacterCount++;
                    else if (entity is MyObjectBuilder_FloatingObject) report.FloatingCount++;
                }

                foreach (var comp in dict.Values)
                    comp.FormattedBuildTime = FormatBuildTime(comp.BuildTimeSeconds);
                report.FormattedBuildTime = FormatBuildTime(report.TotalBuildTimeSeconds);
                report.Components.AddRange(dict.Values.OrderByDescending(c => c.Count));
                return report;
            }, ct);
        }

        // --- Import / Export / Creation ---

        private static MyObjectBuilder_CubeGrid CloneGrid(MyObjectBuilder_CubeGrid source, bool stripOwner)
        {
            var xml = SpaceEngineersApi.Serialize<MyObjectBuilder_CubeGrid>(source);
            var copy = SpaceEngineersApi.Deserialize<MyObjectBuilder_CubeGrid>(xml);
            copy.EntityId = SpaceEngineersApi.GenerateEntityId(VRage.MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY);
            if (copy.CubeBlocks != null)
            {
                foreach (var b in copy.CubeBlocks)
                {
                    if (b.EntityId != 0)
                        b.EntityId = SpaceEngineersApi.GenerateEntityId(VRage.MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY);
                    if (stripOwner)
                    {
                        b.Owner = 0;
                        b.BuiltBy = 0;
                    }
                }
            }
            return copy;
        }

        public string ExportBlueprint(long gridEntityId, string blueprintName)
        {
            var grid = FindGrid(gridEntityId);
            if (grid == null) throw new InvalidOperationException("Select a CubeGrid to export as a Blueprint.");

            SeKernelHost.Initialize();
            string safeName = string.IsNullOrWhiteSpace(blueprintName) ? (grid.DisplayName ?? "Blueprint") : blueprintName.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(c, '_');

            string dir = Path.Combine(SeKernelHost.UserDataPath, "Blueprints", "local", safeName);
            Directory.CreateDirectory(dir);
            string bpPath = Path.Combine(dir, "bp.sbc");

            var copy = CloneGrid(grid, stripOwner: true);
            var bp = new MyObjectBuilder_ShipBlueprintDefinition
            {
                Id = new SerializableDefinitionId(typeof(MyObjectBuilder_ShipBlueprintDefinition), safeName),
                DisplayName = safeName,
                CubeGrids = new[] { copy }
            };
            var defs = new MyObjectBuilder_Definitions
            {
                ShipBlueprints = new[] { bp }
            };

            SpaceEngineersApi.WriteSpaceEngineersFile(defs, bpPath);
            BlueprintLibraryService.ClearCache();
            return bpPath;
        }

        public void ExportPrefab(long gridEntityId, string filePath, bool stripOwner = true)
        {
            var grid = FindGrid(gridEntityId);
            if (grid == null) throw new InvalidOperationException("Select a CubeGrid to export as a Prefab.");

            var copy = CloneGrid(grid, stripOwner);
            var name = Path.GetFileNameWithoutExtension(filePath);
            var prefab = new MyObjectBuilder_PrefabDefinition
            {
                Id = new SerializableDefinitionId(typeof(MyObjectBuilder_PrefabDefinition), name),
                CubeGrids = new[] { copy }
            };
            var defs = new MyObjectBuilder_Definitions { Prefabs = new[] { prefab } };
            SpaceEngineersApi.WriteSpaceEngineersFile(defs, filePath);
        }

        public void ExportSpawnGroup(long gridEntityId, string filePath, bool stripOwner = true)
        {
            var grid = FindGrid(gridEntityId);
            if (grid == null) throw new InvalidOperationException("Select a CubeGrid to export as a Spawn Group.");

            var name = Path.GetFileNameWithoutExtension(filePath);
            string prefabFile = Path.Combine(Path.GetDirectoryName(filePath) ?? string.Empty, name + "_Prefab.sbc");
            ExportPrefab(gridEntityId, prefabFile, stripOwner);

            var sg = new MyObjectBuilder_SpawnGroupDefinition
            {
                Id = new SerializableDefinitionId(typeof(MyObjectBuilder_SpawnGroupDefinition), name),
                Frequency = 1.0f,
                IsEncounter = true,
                Prefabs = new[]
                {
                    new MyObjectBuilder_SpawnGroupDefinition.SpawnGroupPrefab
                    {
                        SubtypeId = name,
                        Position = Vector3.Zero,
                        Speed = 0f
                    }
                }
            };
            var defs = new MyObjectBuilder_Definitions { SpawnGroups = new[] { sg } };
            SpaceEngineersApi.WriteSpaceEngineersFile(defs, filePath);
        }

        public void ExportSandboxObject(long entityId, string filePath, bool stripOwner = false)
        {
            var entity = FindEntity(entityId);
            if (entity == null) throw new InvalidOperationException("Select an entity to export.");

            if (entity is MyObjectBuilder_CubeGrid grid)
            {
                var copy = CloneGrid(grid, stripOwner);
                SpaceEngineersApi.WriteSpaceEngineersFile(copy, filePath);
            }
            else
            {
                SpaceEngineersApi.WriteSpaceEngineersFile(entity, filePath);
            }
        }

        public int ImportSandboxFile(string filePath)
        {
            if (!IsWorldLoaded || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return 0;

            var pos = PlayerPosition + new Vector3D(0, 0, -50);
            int added = 0;

            if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Definitions>(filePath, out var defs, out _, out _))
            {
                var grids = defs.ShipBlueprints?.SelectMany(b => b.CubeGrids ?? Array.Empty<MyObjectBuilder_CubeGrid>()).ToList()
                    ?? defs.Prefabs?.SelectMany(p => p.CubeGrids ?? Array.Empty<MyObjectBuilder_CubeGrid>()).ToList();

                if (grids != null && grids.Count > 0)
                {
                    foreach (var g in grids)
                    {
                        var copy = CloneGrid(g, stripOwner: false);
                        copy.PositionAndOrientation = new VRage.MyPositionAndOrientation(pos, Vector3.Forward, Vector3.Up);
                        _sector.SectorObjects.Add(copy);
                        pos += new Vector3D(0, 20, 0);
                        added++;
                    }
                }
            }
            else if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_CubeGrid>(filePath, out var grid, out _, out _))
            {
                var copy = CloneGrid(grid, stripOwner: false);
                copy.PositionAndOrientation = new VRage.MyPositionAndOrientation(pos, Vector3.Forward, Vector3.Up);
                _sector.SectorObjects.Add(copy);
                added = 1;
            }
            else if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_FloatingObject>(filePath, out var fl, out _, out _))
            {
                fl.EntityId = SpaceEngineersApi.GenerateEntityId(VRage.MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY);
                fl.PositionAndOrientation = new VRage.MyPositionAndOrientation(pos, Vector3.Forward, Vector3.Up);
                _sector.SectorObjects.Add(fl);
                added = 1;
            }

            if (added > 0) IsModified = true;
            return added;
        }

        public long CreateFloatingObject(string itemCategory, string subtypeName, decimal amount)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            if (string.IsNullOrWhiteSpace(subtypeName)) throw new ArgumentException("Subtype name is required.");

            MyObjectBuilder_PhysicalObject content;
            switch (itemCategory)
            {
                case "Ore":
                    content = new MyObjectBuilder_Ore { SubtypeName = subtypeName.Trim() };
                    break;
                case "Ingot":
                    content = new MyObjectBuilder_Ingot { SubtypeName = subtypeName.Trim() };
                    break;
                case "AmmoMagazine":
                    content = new MyObjectBuilder_AmmoMagazine { SubtypeName = subtypeName.Trim() };
                    break;
                case "PhysicalGunObject":
                    content = new MyObjectBuilder_PhysicalGunObject { SubtypeName = subtypeName.Trim() };
                    break;
                default:
                    content = new MyObjectBuilder_Component { SubtypeName = subtypeName.Trim() };
                    break;
            }

            var pos = PlayerPosition + new Vector3D(0, 0, -5);
            var floating = new MyObjectBuilder_FloatingObject
            {
                EntityId = SpaceEngineersApi.GenerateEntityId(VRage.MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                PositionAndOrientation = new VRage.MyPositionAndOrientation(pos, Vector3.Forward, Vector3.Up),
                Item = new MyObjectBuilder_InventoryItem
                {
                    Amount = (VRage.MyFixedPoint)Math.Max(1m, amount),
                    PhysicalContent = content
                }
            };

            _undoManager.Execute(new DelegateUndoAction(
                $"Create {subtypeName} x{amount}",
                () => _sector.SectorObjects.Add(floating),
                () => _sector.SectorObjects.Remove(floating)));
            IsModified = true;
            return floating.EntityId;
        }

        // --- Grid Customizer, Construct & Cube Actions ---

        public int ApplyArmorSkin(long gridEntityId, string skinSubtypeId)
        {
            var grid = FindGrid(gridEntityId);
            if (grid == null) return 0;
            int changed = GridCustomizerService.ApplyArmorSkin(new[] { grid }, skinSubtypeId);
            if (changed > 0) IsModified = true;
            return changed;
        }

        public List<PbScriptEntry> GetProgrammableBlocks(long gridEntityId)
        {
            var grid = FindGrid(gridEntityId);
            return grid == null ? new List<PbScriptEntry>() : GridCustomizerService.ExtractProgrammableBlocks(new[] { grid });
        }

        public bool SaveProgrammableBlockScript(PbScriptEntry entry, string newProgram)
        {
            if (entry == null) return false;
            if (GridCustomizerService.UpdateProgrammableBlockScript(entry, newProgram))
            {
                IsModified = true;
                return true;
            }
            return false;
        }

        public List<CustomDataEntry> GetCustomDataBlocks(long gridEntityId, string filter = null)
        {
            var grid = FindGrid(gridEntityId);
            return grid == null ? new List<CustomDataEntry>() : GridCustomizerService.FindCustomDataBlocks(new[] { grid }, filter);
        }

        public bool SaveCustomData(CustomDataEntry entry, string newCustomData)
        {
            if (entry?.Block == null) return false;
            entry.Block.PublicDescription = newCustomData ?? string.Empty;
            entry.CustomData = entry.Block.PublicDescription;
            IsModified = true;
            return true;
        }

        public List<OwnerPcuSummary> GetOwnerPcu(long gridEntityId)
        {
            var grid = FindGrid(gridEntityId);
            return grid == null ? new List<OwnerPcuSummary>() : GridCustomizerService.ComputePcuByOwner(new[] { grid });
        }

        public bool ConvertGridStatic(long gridEntityId, bool isStatic)
        {
            var grid = FindGrid(gridEntityId);
            if (grid == null || grid.IsStatic == isStatic) return false;

            bool prev = grid.IsStatic;
            grid.IsStatic = isStatic;
            if (isStatic)
            {
                grid.LinearVelocity = Vector3.Zero;
                grid.AngularVelocity = Vector3.Zero;
            }
            _undoManager.Execute(new DelegateUndoAction(
                isStatic ? $"Convert {grid.DisplayName} to Station" : $"Convert {grid.DisplayName} to Ship",
                () => grid.IsStatic = isStatic,
                () => grid.IsStatic = prev));
            IsModified = true;
            return true;
        }

        public int ConvertGridArmor(long gridEntityId, bool toHeavy)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return 0;

            int changed = 0;
            foreach (var b in grid.CubeBlocks)
            {
                if (string.IsNullOrEmpty(b.SubtypeName)) continue;
                if (toHeavy && b.SubtypeName.Contains("LightArmor"))
                {
                    b.SubtypeName = b.SubtypeName.Replace("LightArmor", "HeavyArmor");
                    changed++;
                }
                else if (!toHeavy && b.SubtypeName.Contains("HeavyArmor"))
                {
                    b.SubtypeName = b.SubtypeName.Replace("HeavyArmor", "LightArmor");
                    changed++;
                }
            }
            if (changed > 0) IsModified = true;
            return changed;
        }

        public int SetGridBuildPercent(long gridEntityId, float buildPercent)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return 0;

            float clamped = Math.Max(0.005f, Math.Min(1.0f, buildPercent));
            int changed = 0;
            foreach (var b in grid.CubeBlocks)
            {
                b.BuildPercent = clamped;
                b.IntegrityPercent = clamped;
                changed++;
            }
            if (changed > 0) IsModified = true;
            return changed;
        }

        public int EnableGridInertiaTensor(long gridEntityId)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return 0;

            int count = 0;
            foreach (var b in grid.CubeBlocks)
            {
                if (b is MyObjectBuilder_MotorStator stator && !stator.ShareInertiaTensor)
                {
                    stator.ShareInertiaTensor = true;
                    count++;
                }
                else if (b is MyObjectBuilder_PistonBase piston && !piston.ShareInertiaTensor)
                {
                    piston.ShareInertiaTensor = true;
                    count++;
                }
            }
            if (count > 0) IsModified = true;
            return count;
        }

        public bool SnapGridAboveNearestPlanet(long gridEntityId, double clearanceMeters = 150.0)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.PositionAndOrientation == null || _sector?.SectorObjects == null) return false;

            var gridPos = (Vector3D)grid.PositionAndOrientation.Value.Position;
            MyObjectBuilder_Planet nearest = null;
            double nearestDist = double.MaxValue;

            foreach (var planet in _sector.SectorObjects.OfType<MyObjectBuilder_Planet>())
            {
                if (!planet.PositionAndOrientation.HasValue) continue;
                double d = Vector3D.Distance(gridPos, (Vector3D)planet.PositionAndOrientation.Value.Position);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    nearest = planet;
                }
            }

            if (nearest == null || !nearest.PositionAndOrientation.HasValue) return false;

            var planetPos = (Vector3D)nearest.PositionAndOrientation.Value.Position;
            var newPos = GpsCoordinate.ComputePlanetSnapPosition(gridPos, planetPos, nearest.Radius, clearanceMeters);
            return UpdateEntityPosition(gridEntityId, newPos.X, newPos.Y, newPos.Z);
        }

        public List<long> GetJoinedGridIds(long rootGridId, bool includeConnectorsAndLandingGear = true)
        {
            if (_sector?.SectorObjects == null) return new List<long>();
            var grids = _sector.SectorObjects.OfType<MyObjectBuilder_CubeGrid>();
            var graph = ConstructGraph.Build(grids);
            return graph.GetConnectedComponent(rootGridId, includeConnectorsAndLandingGear)
                .Select(g => g.EntityId)
                .ToList();
        }

        public bool DeleteCube(long gridEntityId, int minX, int minY, int minZ, string subtypeName)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return false;

            var target = grid.CubeBlocks.FirstOrDefault(b => b.Min.X == minX && b.Min.Y == minY && b.Min.Z == minZ && b.SubtypeName == subtypeName);
            if (target == null) return false;

            grid.CubeBlocks.Remove(target);
            _undoManager.Execute(new DelegateUndoAction(
                $"Delete cube {subtypeName}",
                () => grid.CubeBlocks.Remove(target),
                () => grid.CubeBlocks.Add(target)));
            IsModified = true;
            return true;
        }

        public bool SetCubeOwner(long gridEntityId, int minX, int minY, int minZ, string subtypeName, long ownerId)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return false;

            var target = grid.CubeBlocks.FirstOrDefault(b => b.Min.X == minX && b.Min.Y == minY && b.Min.Z == minZ && b.SubtypeName == subtypeName);
            if (target == null) return false;

            target.Owner = ownerId;
            IsModified = true;
            return true;
        }

        public bool SetCubeBuildPercent(long gridEntityId, int minX, int minY, int minZ, string subtypeName, float buildPercent)
        {
            var grid = FindGrid(gridEntityId);
            if (grid?.CubeBlocks == null) return false;

            var target = grid.CubeBlocks.FirstOrDefault(b => b.Min.X == minX && b.Min.Y == minY && b.Min.Z == minZ && b.SubtypeName == subtypeName);
            if (target == null) return false;

            float clamped = Math.Max(0.005f, Math.Min(1.0f, buildPercent));
            target.BuildPercent = clamped;
            target.IntegrityPercent = clamped;
            IsModified = true;
            return true;
        }

        // --- 3D / Voxel / Image Importers ---

        public Task<int> ImportImageAsGridAsync(string imagePath, int maxDimension, bool largeGrid, bool heavyArmor, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                var grid = SeImporters.ImportImageAsGrid(imagePath, maxDimension, largeGrid, heavyArmor, PlayerPosition + new Vector3D(0, 0, -50));
                if (grid.CubeBlocks == null || grid.CubeBlocks.Count == 0) return 0;

                _undoManager.Execute(new DelegateUndoAction(
                    $"Import image {grid.DisplayName}",
                    () => _sector.SectorObjects.Add(grid),
                    () => _sector.SectorObjects.Remove(grid)));
                IsModified = true;
                return grid.CubeBlocks.Count;
            }, ct);
        }

        public Task<int> Import3DModelAsGridAsync(string modelPath, int maxDimension, bool largeGrid, bool heavyArmor, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                var grid = SeImporters.Import3DModelAsGrid(modelPath, maxDimension, largeGrid, heavyArmor, PlayerPosition + new Vector3D(0, 0, -50));
                if (grid.CubeBlocks == null || grid.CubeBlocks.Count == 0) return 0;

                _undoManager.Execute(new DelegateUndoAction(
                    $"Import 3D model {grid.DisplayName}",
                    () => _sector.SectorObjects.Add(grid),
                    () => _sector.SectorObjects.Remove(grid)));
                IsModified = true;
                return grid.CubeBlocks.Count;
            }, ct);
        }

        public string ImportVoxelFile(string vx2Path)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            var voxel = SeImporters.ImportVoxelFile(vx2Path, ActiveWorld.DirectoryPath, PlayerPosition + new Vector3D(0, 0, -120));
            _undoManager.Execute(new DelegateUndoAction(
                $"Import voxel {voxel.StorageName}",
                () => _sector.SectorObjects.Add(voxel),
                () => _sector.SectorObjects.Remove(voxel)));
            IsModified = true;
            return voxel.StorageName;
        }

        public Task<int> GenerateAsteroidFieldAsync(int count, double minRadius, double maxRadius, double minDist, double maxDist, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            return Task.Run(() =>
            {
                count = Math.Max(1, Math.Min(50, count));
                var rng = new Random();
                var created = new List<MyObjectBuilder_VoxelMap>(count);
                for (int i = 0; i < count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    double r = minRadius + rng.NextDouble() * Math.Max(1, maxRadius - minRadius);
                    double d = minDist + rng.NextDouble() * Math.Max(10, maxDist - minDist);
                    double theta = rng.NextDouble() * Math.PI * 2;
                    double phi = Math.Acos(2 * rng.NextDouble() - 1);
                    var offset = new Vector3D(
                        d * Math.Sin(phi) * Math.Cos(theta),
                        d * Math.Sin(phi) * Math.Sin(theta),
                        d * Math.Cos(phi));
                    var vm = SeVoxelTools.CreateProceduralAsteroid(
                        ActiveWorld.DirectoryPath,
                        $"AsteroidField_{i + 1}",
                        r,
                        rng.Next(),
                        PlayerPosition + offset);
                    created.Add(vm);
                }

                _undoManager.Execute(new DelegateUndoAction(
                    $"Generate {created.Count} asteroid(s)",
                    () => { foreach (var v in created) _sector.SectorObjects.Add(v); },
                    () => { foreach (var v in created) _sector.SectorObjects.Remove(v); }));
                IsModified = true;
                return created.Count;
            }, ct);
        }

        public Task<string> Import3DModelAsVoxelAsync(string modelPath, int maxDimension, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                var cells = SeImporters.VoxelizeModelToCells(modelPath, maxDimension);
                var vm = SeVoxelTools.CreateVoxelFromCells(
                    ActiveWorld.DirectoryPath,
                    Path.GetFileNameWithoutExtension(modelPath),
                    cells,
                    maxDimension,
                    PlayerPosition + new Vector3D(0, 0, -120));

                _undoManager.Execute(new DelegateUndoAction(
                    $"Import 3D asteroid {vm.StorageName}",
                    () => _sector.SectorObjects.Add(vm),
                    () => _sector.SectorObjects.Remove(vm)));
                IsModified = true;
                return vm.StorageName;
            }, ct);
        }

        public Task<string> MergeVoxelsAsync(long voxelId1, long voxelId2, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("Load a world first.");
            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                var v1 = FindEntity(voxelId1) as MyObjectBuilder_VoxelMap;
                var v2 = FindEntity(voxelId2) as MyObjectBuilder_VoxelMap;
                if (v1 == null || v2 == null)
                    throw new InvalidOperationException("Select 2 Voxel/Asteroid entities to merge.");

                var merged = SeVoxelTools.MergeTwoVoxels(ActiveWorld.DirectoryPath, v1, v2);
                _undoManager.Execute(new DelegateUndoAction(
                    $"Merge voxels -> {merged.StorageName}",
                    () => _sector.SectorObjects.Add(merged),
                    () => _sector.SectorObjects.Remove(merged)));
                IsModified = true;
                return merged.StorageName;
            }, ct);
        }

        public bool RegeneratePlanet(long planetId, int seed, float radius)
        {
            var planet = FindEntity(planetId) as MyObjectBuilder_Planet;
            if (planet == null) return false;

            planet.Seed = seed;
            planet.Radius = radius;
            planet.MinimumSurfaceRadius = radius * 0.97f;
            planet.MaximumHillRadius = radius * 1.05f;

            if (!string.IsNullOrEmpty(ActiveWorld?.DirectoryPath) && !string.IsNullOrEmpty(planet.StorageName))
            {
                var vx2 = Path.Combine(ActiveWorld.DirectoryPath, planet.StorageName + ".vx2");
                if (File.Exists(vx2))
                {
                    try { File.Delete(vx2); } catch { }
                }
            }
            IsModified = true;
            return true;
        }

        // --- Advanced Grid, Cube, Inventory & Construction ---

        public List<PlayerIdentitySummary> GetWorldPlayers()
        {
            var list = new List<PlayerIdentitySummary>
            {
                new PlayerIdentitySummary { IdentityId = 0, DisplayName = "Neutral / Nobody" }
            };
            if (_checkpoint?.Identities != null)
            {
                foreach (var id in _checkpoint.Identities)
                {
                    if (id.IdentityId != 0)
                    {
                        list.Add(new PlayerIdentitySummary
                        {
                            IdentityId = id.IdentityId,
                            DisplayName = string.IsNullOrWhiteSpace(id.DisplayName) ? $"Player {id.IdentityId}" : id.DisplayName
                        });
                    }
                }
            }
            return list;
        }

        public List<string> GetAvailableCubeSubtypes(bool largeGrid)
        {
            SeKernelHost.LoadDefinitions();
            var size = largeGrid ? MyCubeSize.Large : MyCubeSize.Small;
            return SpaceEngineersCore.Resources.CubeBlockDefinitions
                .Where(d => d.CubeSize == size && !string.IsNullOrWhiteSpace(d.Id.SubtypeName))
                .Select(d => d.Id.SubtypeName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();
        }

        public int ReplaceCubes(long gridId, string fromSubtype, string toSubtype)
        {
            var grid = FindGrid(gridId);
            if (grid?.CubeBlocks == null || string.IsNullOrWhiteSpace(fromSubtype) || string.IsNullOrWhiteSpace(toSubtype))
                return 0;

            int count = 0;
            foreach (var b in grid.CubeBlocks)
            {
                if (string.Equals(b.SubtypeName, fromSubtype, StringComparison.OrdinalIgnoreCase))
                {
                    b.SubtypeName = toSubtype.Trim();
                    count++;
                }
            }
            if (count > 0) IsModified = true;
            return count;
        }

        public bool SetCubeColor(long gridId, int minX, int minY, int minZ, string subtypeName, byte r, byte g, byte b)
        {
            var grid = FindGrid(gridId);
            var target = grid?.CubeBlocks?.FirstOrDefault(c => c.Min.X == minX && c.Min.Y == minY && c.Min.Z == minZ && c.SubtypeName == subtypeName);
            if (target == null) return false;

            target.ColorMaskHSV = SeImporters.RgbBytesToSeHsv(r, g, b);
            IsModified = true;
            return true;
        }

        public int SetMatchingCubesColor(long gridId, string subtypeName, byte r, byte g, byte b)
        {
            var grid = FindGrid(gridId);
            if (grid?.CubeBlocks == null || string.IsNullOrWhiteSpace(subtypeName)) return 0;

            var hsv = SeImporters.RgbBytesToSeHsv(r, g, b);
            int count = 0;
            foreach (var c in grid.CubeBlocks)
            {
                if (string.Equals(c.SubtypeName, subtypeName, StringComparison.OrdinalIgnoreCase))
                {
                    c.ColorMaskHSV = hsv;
                    count++;
                }
            }
            if (count > 0) IsModified = true;
            return count;
        }

        private static (byte R, byte G, byte B) SeHsvToRgb(VRage.SerializableVector3 hsvOffset)
        {
            float h = ((hsvOffset.X % 1f) + 1f) % 1f;
            float s = Math.Max(0f, Math.Min(1f, hsvOffset.Y + 0.8f));
            float v = Math.Max(0f, Math.Min(1f, hsvOffset.Z + 0.45f));

            float c = v * s;
            float x = c * (1f - Math.Abs((h * 6f) % 2f - 1f));
            float m = v - c;
            float r1 = 0, g1 = 0, b1 = 0;
            int sector = (int)(h * 6f);
            switch (sector)
            {
                case 0: r1 = c; g1 = x; b1 = 0; break;
                case 1: r1 = x; g1 = c; b1 = 0; break;
                case 2: r1 = 0; g1 = c; b1 = x; break;
                case 3: r1 = 0; g1 = x; b1 = c; break;
                case 4: r1 = x; g1 = 0; b1 = c; break;
                default: r1 = c; g1 = 0; b1 = x; break;
            }
            return (
                (byte)Math.Round((r1 + m) * 255f),
                (byte)Math.Round((g1 + m) * 255f),
                (byte)Math.Round((b1 + m) * 255f));
        }

        public bool SetCubeBuiltBy(long gridId, int minX, int minY, int minZ, string subtypeName, long builtById)
        {
            var grid = FindGrid(gridId);
            var target = grid?.CubeBlocks?.FirstOrDefault(c => c.Min.X == minX && c.Min.Y == minY && c.Min.Z == minZ && c.SubtypeName == subtypeName);
            if (target == null) return false;

            target.BuiltBy = builtById;
            IsModified = true;
            return true;
        }

        public bool RotateGrid90(long gridId, int axis)
        {
            var grid = FindGrid(gridId);
            if (grid?.PositionAndOrientation == null) return false;

            var po = grid.PositionAndOrientation.Value;
            Vector3 fwd = po.Forward;
            Vector3 up = po.Up;
            Quaternion q = axis == 0
                ? Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.PiOver2)
                : (axis == 1
                    ? Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2)
                    : Quaternion.CreateFromAxisAngle(Vector3.Forward, MathHelper.PiOver2));

            po.Forward = Vector3.Transform(fwd, q);
            po.Up = Vector3.Transform(up, q);
            grid.PositionAndOrientation = po;
            IsModified = true;
            return true;
        }

        public int MirrorGridX(long gridId)
        {
            var grid = FindGrid(gridId);
            if (grid?.CubeBlocks == null) return 0;

            foreach (var b in grid.CubeBlocks)
            {
                var m = b.Min;
                m.X = -m.X;
                b.Min = m;
            }
            IsModified = true;
            return grid.CubeBlocks.Count;
        }

        public bool MergeGrids(long gridId1, long gridId2)
        {
            var g1 = FindGrid(gridId1);
            var g2 = FindGrid(gridId2);
            if (g1 == null || g2 == null || g1.EntityId == g2.EntityId || g1.GridSizeEnum != g2.GridSizeEnum)
                return false;

            if (g2.CubeBlocks != null)
            {
                if (g1.CubeBlocks == null) g1.CubeBlocks = new List<MyObjectBuilder_CubeBlock>();
                g1.CubeBlocks.AddRange(g2.CubeBlocks);
            }
            _sector.SectorObjects.Remove(g2);
            IsModified = true;
            return true;
        }

        public List<InventoryItemSummary> GetCubeInventory(long gridId, int minX, int minY, int minZ, string subtypeName)
        {
            var list = new List<InventoryItemSummary>();
            var grid = FindGrid(gridId);
            var target = grid?.CubeBlocks?.FirstOrDefault(c => c.Min.X == minX && c.Min.Y == minY && c.Min.Z == minZ && c.SubtypeName == subtypeName);
            var inv = GetBlockInventory(target);
            if (inv?.Items != null)
            {
                SeKernelHost.LoadDefinitions();
                foreach (var item in inv.Items)
                {
                    list.Add(CreateInventoryItemSummary(item));
                }
            }
            return list;
        }

        public bool AddCubeInventoryItem(long gridId, int minX, int minY, int minZ, string subtypeName, string itemCategory, string itemSubtype, decimal amount)
        {
            var grid = FindGrid(gridId);
            var target = grid?.CubeBlocks?.FirstOrDefault(c => c.Min.X == minX && c.Min.Y == minY && c.Min.Z == minZ && c.SubtypeName == subtypeName);
            var inv = GetBlockInventory(target);
            if (inv == null || string.IsNullOrWhiteSpace(itemSubtype)) return false;

            if (inv.Items == null) inv.Items = new List<MyObjectBuilder_InventoryItem>();
            MyObjectBuilder_PhysicalObject content = itemCategory == "Ore"
                ? (MyObjectBuilder_PhysicalObject)new MyObjectBuilder_Ore { SubtypeName = itemSubtype.Trim() }
                : (itemCategory == "Ingot"
                    ? (MyObjectBuilder_PhysicalObject)new MyObjectBuilder_Ingot { SubtypeName = itemSubtype.Trim() }
                    : new MyObjectBuilder_Component { SubtypeName = itemSubtype.Trim() });

            uint nextId = inv.Items.Count > 0 ? inv.Items.Max(i => i.ItemId) + 1 : 0;
            inv.Items.Add(new MyObjectBuilder_InventoryItem
            {
                ItemId = nextId,
                Amount = (VRage.MyFixedPoint)Math.Max(1m, amount),
                PhysicalContent = content
            });
            IsModified = true;
            return true;
        }

        public bool RemoveCubeInventoryItem(long gridId, int minX, int minY, int minZ, string subtypeName, int index)
        {
            var grid = FindGrid(gridId);
            var target = grid?.CubeBlocks?.FirstOrDefault(c => c.Min.X == minX && c.Min.Y == minY && c.Min.Z == minZ && c.SubtypeName == subtypeName);
            var inv = GetBlockInventory(target);
            if (inv?.Items == null || index < 0 || index >= inv.Items.Count) return false;

            inv.Items.RemoveAt(index);
            IsModified = true;
            return true;
        }

        private static MyObjectBuilder_Inventory GetBlockInventory(MyObjectBuilder_CubeBlock block)
        {
            if (block == null) return null;
            if (block.ComponentContainer?.Components != null)
            {
                foreach (var comp in block.ComponentContainer.Components)
                {
                    if (comp.Component is MyObjectBuilder_Inventory inv)
                        return inv;
                }
            }
            return null;
        }

        public Task<WorldResourceSummary> GetGridConstructionAsync(long gridId, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var summary = new WorldResourceSummary();
                var grid = FindGrid(gridId);
                if (grid?.CubeBlocks == null) return summary;

                SeKernelHost.LoadDefinitions();
                summary.GridCount = 1;
                var dict = new Dictionary<string, WorldComponentSummary>(StringComparer.OrdinalIgnoreCase);

                foreach (var b in grid.CubeBlocks)
                {
                    ct.ThrowIfCancellationRequested();
                    summary.TotalBlocks++;
                    if (b.IntegrityPercent < 0.9999f) summary.DamagedBlocks++;

                    var def = SpaceEngineersApi.GetCubeDefinition(b.TypeId, grid.GridSizeEnum, b.SubtypeName);
                    int pcu = def?.PCU ?? 1;
                    float mass = def?.Mass ?? 0f;
                    double buildTime = (def != null && def.IntegrityPointsPerSec > 0f) ? def.MaxIntegrity / def.IntegrityPointsPerSec : 0.0;
                    summary.TotalPcu += pcu;
                    summary.TotalBuildTimeSeconds += buildTime;

                    string key = $"{b.TypeId}:{b.SubtypeName}";
                    if (!dict.TryGetValue(key, out var item))
                    {
                        item = new WorldComponentSummary
                        {
                            TypeId = b.TypeId.ToString(),
                            SubtypeName = b.SubtypeName ?? b.TypeId.ToString(),
                            FriendlyName = ResolveFriendlyName(def?.DisplayNameText, b.SubtypeName, b.TypeId.ToString()),
                            IconPath = ResolveIconPath(def?.Icons)
                        };
                        dict[key] = item;
                    }
                    item.Count++;
                    item.TotalPcu += pcu;
                    item.TotalMassKg += mass;
                    item.BuildTimeSeconds += buildTime;
                }

                foreach (var comp in dict.Values)
                    comp.FormattedBuildTime = FormatBuildTime(comp.BuildTimeSeconds);
                summary.FormattedBuildTime = FormatBuildTime(summary.TotalBuildTimeSeconds);
                summary.Components.AddRange(dict.Values.OrderByDescending(c => c.Count));
                return summary;
            }, ct);
        }

        private static string ResolveFriendlyName(string displayNameText, string subtypeName, string typeId)
        {
            if (!string.IsNullOrWhiteSpace(displayNameText))
                return displayNameText;
            if (!string.IsNullOrWhiteSpace(subtypeName))
                return subtypeName;
            return typeId ?? string.Empty;
        }

        private static string ResolveIconPath(string[] icons)
        {
            var iconRel = icons != null && icons.Length > 0 ? icons[0] : null;
            return !string.IsNullOrWhiteSpace(iconRel) && !string.IsNullOrEmpty(SeKernelHost.ContentPath)
                ? Path.Combine(SeKernelHost.ContentPath, iconRel)
                : null;
        }

        private static (string TypeId, string SubtypeName, string FriendlyName, string IconPath) ResolvePhysicalItem(MyObjectBuilder_PhysicalObject content)
        {
            var typeIdStr = content?.TypeId.ToString() ?? string.Empty;
            var subtype = content?.SubtypeName ?? string.Empty;
            Sandbox.Definitions.MyPhysicalItemDefinition physDef = null;
            if (content != null && Sandbox.Definitions.MyDefinitionManager.Static != null)
            {
                Sandbox.Definitions.MyDefinitionManager.Static.TryGetPhysicalItemDefinition(
                    new VRage.Game.MyDefinitionId(content.TypeId, content.SubtypeId), out physDef);
            }

            return (
                typeIdStr,
                subtype,
                ResolveFriendlyName(physDef?.DisplayNameText, subtype, typeIdStr),
                ResolveIconPath(physDef?.Icons)
            );
        }

        private static InventoryItemSummary CreateInventoryItemSummary(MyObjectBuilder_InventoryItem item)
        {
            var resolved = ResolvePhysicalItem(item?.PhysicalContent);
            return new InventoryItemSummary
            {
                TypeId = resolved.TypeId,
                SubtypeName = resolved.SubtypeName,
                FriendlyName = resolved.FriendlyName,
                IconPath = resolved.IconPath,
                Amount = item != null ? (decimal)item.Amount : 0m
            };
        }

        private static string FormatBuildTime(double totalSeconds)
        {
            if (totalSeconds <= 0)
                return "0s";
            var ts = TimeSpan.FromSeconds(totalSeconds);
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours}h {ts.Minutes:D2}m {ts.Seconds:D2}s";
            if (ts.TotalMinutes >= 1)
                return $"{ts.Minutes}m {ts.Seconds:D2}s";
            return $"{totalSeconds:0.0}s";
        }
    }
}
