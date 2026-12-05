using System;
using System.Collections.Generic;
using VRageMath;

namespace SEToolbox.Core.Kernel
{
    public enum EntityKind
    {
        Unknown,
        LargeGrid,
        SmallGrid,
        Station,
        Planet,
        Voxel,
        Character,
        FloatingObject,
        InventoryBag,
        Meteor
    }

    public sealed class WorldInfo
    {
        public string Name { get; set; }
        public string DirectoryPath { get; set; }
        public string SandboxPath { get; set; }
        public string SectorPath { get; set; }
        public DateTime LastSavedUtc { get; set; }
        public string GameMode { get; set; }
    }

    public sealed class EntitySummary
    {
        public long EntityId { get; set; }
        public EntityKind Kind { get; set; }
        public string KindLabel => Kind.ToString();
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public Vector3D Position { get; set; }
        public double PlayerDistance { get; set; }
        public double Mass { get; set; }
        public int BlockCount { get; set; }
        public double LinearVelocity { get; set; }
        public int TotalPcu { get; set; }
        public string GpsTag { get; set; }
    }

    public sealed class CubeSummary
    {
        public long EntityId { get; set; }
        public string TypeId { get; set; }
        public string SubtypeName { get; set; }
        public string FriendlyName { get; set; }
        public double BuildPercent { get; set; }
        public int Pcu { get; set; }
        public long OwnerId { get; set; }
        public long BuiltById { get; set; }
        public Vector3I Min { get; set; }
        public int MinX => Min.X;
        public int MinY => Min.Y;
        public int MinZ => Min.Z;
        public string SkinSubtypeId { get; set; }
        public string IconPath { get; set; }
        public byte ColorR { get; set; }
        public byte ColorG { get; set; }
        public byte ColorB { get; set; }
        public string ColorHex => $"#{ColorR:X2}{ColorG:X2}{ColorB:X2}";
    }

    public sealed class GridInspection
    {
        public long EntityId { get; set; }
        public string DisplayName { get; set; }
        public int BlockCount { get; set; }
        public int DamagedCount { get; set; }
        public int IncompleteCount { get; set; }
        public int TotalPcu { get; set; }
        public bool IsStatic { get; set; }
        public string GridSize { get; set; }
        public List<CubeSummary> Cubes { get; set; } = new List<CubeSummary>();
    }

    public struct MeshPoint3
    {
        public float X;
        public float Y;
        public float Z;

        public MeshPoint3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public enum GridPreviewMode
    {
        SmartHybrid = 0,
        FastCubes = 1,
        FullMwm = 2
    }

    public sealed class GridMeshBucket
    {
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
        public List<MeshPoint3> Positions { get; } = new List<MeshPoint3>();
        public List<int> TriangleIndices { get; } = new List<int>();
    }

    public sealed class GridMeshData
    {
        public List<MeshPoint3> Positions { get; } = new List<MeshPoint3>();
        public List<int> TriangleIndices { get; } = new List<int>();
        public List<GridMeshBucket> Buckets { get; } = new List<GridMeshBucket>();
        public List<MeshPoint3> WireframeSegments { get; } = new List<MeshPoint3>();
        public int TotalBlocks { get; set; }
        public int RenderedFaces { get; set; }
        public int RenderedTriangles { get; set; }
        public bool UsedFallbackHull { get; set; }
        public double BoundsX { get; set; }
        public double BoundsY { get; set; }
        public double BoundsZ { get; set; }
    }

    public sealed class InventoryItemSummary
    {
        public string TypeId { get; set; }
        public string SubtypeName { get; set; }
        public string FriendlyName { get; set; }
        public string IconPath { get; set; }
        public decimal Amount { get; set; }
    }

    public sealed class EntityDetail
    {
        public long EntityId { get; set; }
        public EntityKind Kind { get; set; }
        public string DisplayName { get; set; }

        // Position & GPS
        public double PosX { get; set; }
        public double PosY { get; set; }
        public double PosZ { get; set; }
        public string GpsTag { get; set; }

        // Planet
        public string PlanetGenerator { get; set; }
        public float PlanetRadius { get; set; }
        public int PlanetSeed { get; set; }
        public float PlanetGravity { get; set; }
        public bool PlanetHasAtmosphere { get; set; }
        public float PlanetOxygenDensity { get; set; }

        // Voxel
        public string VoxelStorageName { get; set; }
        public string VoxelFilePath { get; set; }
        public long VoxelFileSizeBytes { get; set; }

        // Character
        public float CharacterHealth { get; set; }
        public float CharacterEnergy { get; set; }
        public float CharacterOxygen { get; set; }
        public float CharacterHydrogen { get; set; }

        // Floating Object
        public string FloatingItemType { get; set; }
        public string FloatingItemSubtype { get; set; }
        public string FloatingFriendlyName { get; set; }
        public string FloatingIconPath { get; set; }
        public decimal FloatingAmount { get; set; }

        // Meteor
        public float MeteorIntegrity { get; set; }
        public double MeteorVelocity { get; set; }

        // Inventory (Character / Bag)
        public List<InventoryItemSummary> InventoryItems { get; } = new List<InventoryItemSummary>();
    }

    public sealed class WorldComponentSummary
    {
        public string TypeId { get; set; }
        public string SubtypeName { get; set; }
        public string FriendlyName { get; set; }
        public string IconPath { get; set; }
        public int Count { get; set; }
        public int TotalPcu { get; set; }
        public double TotalMassKg { get; set; }
        public double BuildTimeSeconds { get; set; }
        public string FormattedBuildTime { get; set; }
    }

    public sealed class WorldResourceSummary
    {
        public string WorldName { get; set; }
        public string GameMode { get; set; }
        public int TotalEntities { get; set; }
        public int GridCount { get; set; }
        public int PlanetCount { get; set; }
        public int VoxelCount { get; set; }
        public int CharacterCount { get; set; }
        public int FloatingCount { get; set; }
        public int TotalBlocks { get; set; }
        public int TotalPcu { get; set; }
        public int DamagedBlocks { get; set; }
        public double TotalBuildTimeSeconds { get; set; }
        public string FormattedBuildTime { get; set; }
        public List<WorldComponentSummary> Components { get; } = new List<WorldComponentSummary>();
    }

    public sealed class PlayerIdentitySummary
    {
        public long IdentityId { get; set; }
        public string DisplayName { get; set; }
        public override string ToString() => $"{DisplayName} ({IdentityId})";
    }
}
