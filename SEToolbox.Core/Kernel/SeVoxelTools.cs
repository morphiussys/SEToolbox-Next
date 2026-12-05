using System;
using System.Collections.Generic;
using System.IO;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Engine.Voxels;
using SEToolbox.Interop;
using VRage;
using VRage.Game;
using VRage.Game.Voxels;
using VRage.ObjectBuilders;
using VRage.Voxels;
using VRageMath;

namespace SEToolbox.Core.Kernel
{
    public static class SeVoxelTools
    {
        public static MyObjectBuilder_VoxelMap CreateProceduralAsteroid(
            string worldDirectory,
            string baseName,
            double radiusMeters,
            int seed,
            Vector3D position)
        {
            if (string.IsNullOrWhiteSpace(worldDirectory) || !Directory.Exists(worldDirectory))
                throw new DirectoryNotFoundException("World directory not found.");

            int dim = NextPowerOfTwo(Math.Max(32, Math.Min(128, (int)Math.Ceiling(radiusMeters * 2.5))));
            var size = new Vector3I(dim, dim, dim);
            var storage = new MyOctreeStorage(null, size);
            storage.Geometry.Init(storage);

            var data = new MyStorageData();
            data.Resize(size);

            float center = (dim - 1) * 0.5f;
            float r = (float)Math.Min(radiusMeters, center - 3f);
            var rng = new Random(seed);
            float phaseX = (float)(rng.NextDouble() * Math.PI * 2);
            float phaseY = (float)(rng.NextDouble() * Math.PI * 2);
            float phaseZ = (float)(rng.NextDouble() * Math.PI * 2);

            for (int z = 0; z < dim; z++)
            {
                for (int y = 0; y < dim; y++)
                {
                    for (int x = 0; x < dim; x++)
                    {
                        float dx = x - center;
                        float dy = y - center;
                        float dz = z - center;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);

                        float noise = (float)(Math.Sin(x * 0.22f + phaseX) * Math.Cos(y * 0.22f + phaseY) * Math.Sin(z * 0.22f + phaseZ)) * (r * 0.14f);
                        float signed = (r + noise) - dist;
                        byte content = (byte)Math.Max(0, Math.Min(255, (signed + 0.5f) * 255f));
                        var pt = new Vector3I(x, y, z);
                        data.Content(ref pt, content);
                        data.Material(ref pt, content > 0 ? (byte)1 : (byte)0);
                    }
                }
            }

            storage.WriteRange(data, MyStorageDataTypeFlags.ContentAndMaterial, Vector3I.Zero, size - 1);
            storage.Save(out byte[] bytes);
            storage.Close();

            string storageName = MakeUniqueStorageName(worldDirectory, baseName);
            File.WriteAllBytes(Path.Combine(worldDirectory, storageName + ".vx2"), bytes);

            return new MyObjectBuilder_VoxelMap
            {
                EntityId = SpaceEngineersApi.GenerateEntityId(MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                StorageName = storageName,
                MutableStorage = true,
                PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                PositionAndOrientation = new MyPositionAndOrientation(position, Vector3.Forward, Vector3.Up)
            };
        }

        public static MyObjectBuilder_VoxelMap CreateVoxelFromCells(
            string worldDirectory,
            string baseName,
            IEnumerable<Vector3I> cells,
            int maxDim,
            Vector3D position)
        {
            int dim = NextPowerOfTwo(Math.Max(32, Math.Min(128, maxDim + 4)));
            var size = new Vector3I(dim, dim, dim);
            var storage = new MyOctreeStorage(null, size);
            storage.Geometry.Init(storage);

            var data = new MyStorageData();
            data.Resize(size);

            foreach (var c in cells)
            {
                int x = c.X + 2;
                int y = c.Y + 2;
                int z = c.Z + 2;
                if (x >= 0 && x < dim && y >= 0 && y < dim && z >= 0 && z < dim)
                {
                    var pt = new Vector3I(x, y, z);
                    data.Content(ref pt, 255);
                    data.Material(ref pt, 1);
                }
            }

            storage.WriteRange(data, MyStorageDataTypeFlags.ContentAndMaterial, Vector3I.Zero, size - 1);
            storage.Save(out byte[] bytes);
            storage.Close();

            string storageName = MakeUniqueStorageName(worldDirectory, baseName);
            File.WriteAllBytes(Path.Combine(worldDirectory, storageName + ".vx2"), bytes);

            return new MyObjectBuilder_VoxelMap
            {
                EntityId = SpaceEngineersApi.GenerateEntityId(MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                StorageName = storageName,
                MutableStorage = true,
                PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                PositionAndOrientation = new MyPositionAndOrientation(position, Vector3.Forward, Vector3.Up)
            };
        }

        public static MyObjectBuilder_VoxelMap MergeTwoVoxels(
            string worldDirectory,
            MyObjectBuilder_VoxelMap v1,
            MyObjectBuilder_VoxelMap v2)
        {
            string p1 = Path.Combine(worldDirectory, v1.StorageName + ".vx2");
            string p2 = Path.Combine(worldDirectory, v2.StorageName + ".vx2");
            if (!File.Exists(p1) || !File.Exists(p2))
                throw new FileNotFoundException("Both voxel .vx2 files must exist in the world folder.");

            var s1 = MyStorageBase.LoadFromFile(p1, cache: false);
            var s2 = MyStorageBase.LoadFromFile(p2, cache: false);
            try
            {
                var maxSize = Vector3I.Max(s1.Size, s2.Size);
                int dim = NextPowerOfTwo(Math.Max(maxSize.X, Math.Max(maxSize.Y, maxSize.Z)));
                dim = Math.Min(256, dim);
                var outSize = new Vector3I(dim, dim, dim);

                var d1 = new MyStorageData();
                d1.Resize(s1.Size);
                s1.ReadRange(d1, MyStorageDataTypeFlags.ContentAndMaterial, 0, Vector3I.Zero, s1.Size - 1);

                var d2 = new MyStorageData();
                d2.Resize(s2.Size);
                s2.ReadRange(d2, MyStorageDataTypeFlags.ContentAndMaterial, 0, Vector3I.Zero, s2.Size - 1);

                var outData = new MyStorageData();
                outData.Resize(outSize);

                for (int z = 0; z < s1.Size.Z && z < dim; z++)
                    for (int y = 0; y < s1.Size.Y && y < dim; y++)
                        for (int x = 0; x < s1.Size.X && x < dim; x++)
                        {
                            var pt = new Vector3I(x, y, z);
                            byte c = d1.Content(ref pt);
                            if (c > 0)
                            {
                                outData.Content(ref pt, c);
                                outData.Material(ref pt, d1.Material(ref pt));
                            }
                        }

                for (int z = 0; z < s2.Size.Z && z < dim; z++)
                    for (int y = 0; y < s2.Size.Y && y < dim; y++)
                        for (int x = 0; x < s2.Size.X && x < dim; x++)
                        {
                            var pt = new Vector3I(x, y, z);
                            byte c = d2.Content(ref pt);
                            if (c > outData.Content(ref pt))
                            {
                                outData.Content(ref pt, c);
                                outData.Material(ref pt, d2.Material(ref pt));
                            }
                        }

                var outStorage = new MyOctreeStorage(null, outSize);
                outStorage.Geometry.Init(outStorage);
                outStorage.WriteRange(outData, MyStorageDataTypeFlags.ContentAndMaterial, Vector3I.Zero, outSize - 1);
                outStorage.Save(out byte[] bytes);
                outStorage.Close();

                string storageName = MakeUniqueStorageName(worldDirectory, v1.StorageName + "_Merged");
                File.WriteAllBytes(Path.Combine(worldDirectory, storageName + ".vx2"), bytes);

                return new MyObjectBuilder_VoxelMap
                {
                    EntityId = SpaceEngineersApi.GenerateEntityId(MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                    StorageName = storageName,
                    MutableStorage = true,
                    PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                    PositionAndOrientation = v1.PositionAndOrientation
                };
            }
            finally
            {
                s1.Close();
                s2.Close();
            }
        }

        private static string MakeUniqueStorageName(string worldDir, string baseName)
        {
            string clean = string.IsNullOrWhiteSpace(baseName) ? "Asteroid" : baseName;
            foreach (char c in Path.GetInvalidFileNameChars())
                clean = clean.Replace(c, '_');

            string name = clean;
            int idx = 1;
            while (File.Exists(Path.Combine(worldDir, name + ".vx2")))
                name = $"{clean}_{idx++}";
            return name;
        }

        private static int NextPowerOfTwo(int v)
        {
            int p = 32;
            while (p < v && p < 256) p <<= 1;
            return p;
        }
    }
}
