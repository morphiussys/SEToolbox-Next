using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using SEToolbox.Interop;
using VRage;
using VRage.Game;
using VRage.ObjectBuilders;
using VRageMath;

namespace SEToolbox.Core.Kernel
{
    public static class SeImporters
    {
        public static MyObjectBuilder_CubeGrid ImportImageAsGrid(
            string imagePath,
            int maxDimension,
            bool largeGrid,
            bool heavyArmor,
            Vector3D position)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
                throw new FileNotFoundException("Image file not found.", imagePath);

            maxDimension = Math.Max(4, Math.Min(256, maxDimension));

            using (var src = new Bitmap(imagePath))
            {
                double scale = Math.Min(1.0, (double)maxDimension / Math.Max(src.Width, src.Height));
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));

                using (var bmp = new Bitmap(w, h))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, 0, 0, w, h);
                    }

                    string subtype = GetArmorSubtype(largeGrid, heavyArmor);
                    var blocks = new List<MyObjectBuilder_CubeBlock>(w * h);

                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            var px = bmp.GetPixel(x, y);
                            if (px.A < 128)
                                continue;

                            blocks.Add(new MyObjectBuilder_CubeBlock
                            {
                                SubtypeName = subtype,
                                Min = new SerializableVector3I(x, h - 1 - y, 0),
                                ColorMaskHSV = RgbToSeHsv(px.R, px.G, px.B),
                                BuildPercent = 1f,
                                IntegrityPercent = 1f
                            });
                        }
                    }

                    return CreateGrid(Path.GetFileNameWithoutExtension(imagePath), largeGrid, position, blocks);
                }
            }
        }

        public static MyObjectBuilder_CubeGrid Import3DModelAsGrid(
            string modelPath,
            int maxDimension,
            bool largeGrid,
            bool heavyArmor,
            Vector3D position)
        {
            var cells = VoxelizeModelToCells(modelPath, maxDimension);
            string subtype = GetArmorSubtype(largeGrid, heavyArmor);
            var blocks = new List<MyObjectBuilder_CubeBlock>(cells.Count);
            foreach (var cell in cells)
            {
                blocks.Add(new MyObjectBuilder_CubeBlock
                {
                    SubtypeName = subtype,
                    Min = cell,
                    ColorMaskHSV = new SerializableVector3(0f, -0.8f, 0.2f),
                    BuildPercent = 1f,
                    IntegrityPercent = 1f
                });
            }

            return CreateGrid(Path.GetFileNameWithoutExtension(modelPath), largeGrid, position, blocks);
        }

        public static HashSet<Vector3I> VoxelizeModelToCells(string modelPath, int maxDimension)
        {
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
                throw new FileNotFoundException("3D model file not found.", modelPath);

            maxDimension = Math.Max(4, Math.Min(128, maxDimension));
            var ext = (Path.GetExtension(modelPath) ?? string.Empty).ToLowerInvariant();
            List<(Vector3 A, Vector3 B, Vector3 C)> triangles;

            if (ext == ".obj")
                triangles = ParseObj(modelPath);
            else if (ext == ".stl")
                triangles = ParseStl(modelPath);
            else
                throw new NotSupportedException($"Unsupported 3D format '{ext}'. Supported: .obj, .stl");

            if (triangles.Count == 0)
                throw new InvalidOperationException("No triangles found in 3D model.");

            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var tri in triangles)
            {
                min = Vector3.Min(min, Vector3.Min(tri.A, Vector3.Min(tri.B, tri.C)));
                max = Vector3.Max(max, Vector3.Max(tri.A, Vector3.Max(tri.B, tri.C)));
            }

            var size = max - min;
            float maxExtent = Math.Max(0.0001f, Math.Max(size.X, Math.Max(size.Y, size.Z)));
            float scale = (maxDimension - 1) / maxExtent;

            var cells = new HashSet<Vector3I>();
            foreach (var tri in triangles)
            {
                var a = (tri.A - min) * scale;
                var b = (tri.B - min) * scale;
                var c = (tri.C - min) * scale;

                float ab = Vector3.Distance(a, b);
                float ac = Vector3.Distance(a, c);
                float bc = Vector3.Distance(b, c);
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(ab, Math.Max(ac, bc)) / 0.4f));

                for (int i = 0; i <= steps; i++)
                {
                    float u = (float)i / steps;
                    for (int j = 0; j <= steps - i; j++)
                    {
                        float v = (float)j / steps;
                        float w = 1f - u - v;
                        var pt = a * w + b * u + c * v;
                        cells.Add(new Vector3I(
                            (int)Math.Round(pt.X),
                            (int)Math.Round(pt.Y),
                            (int)Math.Round(pt.Z)));
                    }
                }
            }

            return cells;
        }

        public static SerializableVector3 RgbBytesToSeHsv(byte r, byte g, byte b) => RgbToSeHsv(r, g, b);

        public static MyObjectBuilder_VoxelMap ImportVoxelFile(string vx2Path, string worldDirectory, Vector3D position)
        {
            if (string.IsNullOrWhiteSpace(vx2Path) || !File.Exists(vx2Path))
                throw new FileNotFoundException("Voxel file not found.", vx2Path);
            if (string.IsNullOrWhiteSpace(worldDirectory) || !Directory.Exists(worldDirectory))
                throw new DirectoryNotFoundException("World directory not found.");

            string baseName = Path.GetFileNameWithoutExtension(vx2Path);
            string storageName = baseName;
            string dest = Path.Combine(worldDirectory, storageName + ".vx2");
            int suffix = 1;
            while (File.Exists(dest))
            {
                storageName = $"{baseName}_{suffix++}";
                dest = Path.Combine(worldDirectory, storageName + ".vx2");
            }

            File.Copy(vx2Path, dest, overwrite: false);

            return new MyObjectBuilder_VoxelMap
            {
                EntityId = SpaceEngineersApi.GenerateEntityId(MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                StorageName = storageName,
                MutableStorage = true,
                PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                PositionAndOrientation = new MyPositionAndOrientation(position, Vector3.Forward, Vector3.Up)
            };
        }

        private static string GetArmorSubtype(bool largeGrid, bool heavyArmor)
        {
            if (largeGrid)
                return heavyArmor ? "LargeHeavyBlockArmorBlock" : "LargeBlockArmorBlock";
            return heavyArmor ? "SmallHeavyBlockArmorBlock" : "SmallBlockArmorBlock";
        }

        private static MyObjectBuilder_CubeGrid CreateGrid(string name, bool largeGrid, Vector3D position, List<MyObjectBuilder_CubeBlock> blocks)
        {
            return new MyObjectBuilder_CubeGrid
            {
                EntityId = SpaceEngineersApi.GenerateEntityId(MyEntityIdentifier.ID_OBJECT_TYPE.ENTITY),
                DisplayName = string.IsNullOrWhiteSpace(name) ? "Imported Grid" : name,
                GridSizeEnum = largeGrid ? MyCubeSize.Large : MyCubeSize.Small,
                IsStatic = false,
                DestructibleBlocks = true,
                Editable = true,
                PersistentFlags = MyPersistentEntityFlags2.InScene | MyPersistentEntityFlags2.Enabled,
                PositionAndOrientation = new MyPositionAndOrientation(position, Vector3.Forward, Vector3.Up),
                CubeBlocks = blocks
            };
        }

        private static SerializableVector3 RgbToSeHsv(byte r, byte g, byte b)
        {
            var col = System.Drawing.Color.FromArgb(r, g, b);
            float h = col.GetHue() / 360f;
            float s = col.GetSaturation();
            float v = col.GetBrightness();
            return new SerializableVector3(h, s - 0.8f, v - 0.45f);
        }

        private static List<(Vector3 A, Vector3 B, Vector3 C)> ParseObj(string path)
        {
            var verts = new List<Vector3>();
            var tris = new List<(Vector3, Vector3, Vector3)>();

            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 4 && parts[0] == "v")
                {
                    if (float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                        float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                        float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                    {
                        verts.Add(new Vector3(x, y, z));
                    }
                }
                else if (parts.Length >= 4 && parts[0] == "f")
                {
                    var faceIdx = new List<int>(parts.Length - 1);
                    for (int i = 1; i < parts.Length; i++)
                    {
                        var token = parts[i].Split('/')[0];
                        if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
                        {
                            int resolved = idx > 0 ? idx - 1 : verts.Count + idx;
                            if (resolved >= 0 && resolved < verts.Count)
                                faceIdx.Add(resolved);
                        }
                    }

                    for (int i = 1; i + 1 < faceIdx.Count; i++)
                        tris.Add((verts[faceIdx[0]], verts[faceIdx[i]], verts[faceIdx[i + 1]]));
                }
            }

            return tris;
        }

        private static List<(Vector3 A, Vector3 B, Vector3 C)> ParseStl(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 84)
            {
                uint triCount = BitConverter.ToUInt32(bytes, 80);
                if (84L + triCount * 50L == bytes.Length)
                {
                    var tris = new List<(Vector3, Vector3, Vector3)>((int)triCount);
                    int offset = 84;
                    for (uint i = 0; i < triCount; i++)
                    {
                        var a = new Vector3(
                            BitConverter.ToSingle(bytes, offset + 12),
                            BitConverter.ToSingle(bytes, offset + 16),
                            BitConverter.ToSingle(bytes, offset + 20));
                        var b = new Vector3(
                            BitConverter.ToSingle(bytes, offset + 24),
                            BitConverter.ToSingle(bytes, offset + 28),
                            BitConverter.ToSingle(bytes, offset + 32));
                        var c = new Vector3(
                            BitConverter.ToSingle(bytes, offset + 36),
                            BitConverter.ToSingle(bytes, offset + 40),
                            BitConverter.ToSingle(bytes, offset + 44));
                        tris.Add((a, b, c));
                        offset += 50;
                    }
                    return tris;
                }
            }

            // Fallback: ASCII STL
            var asciiTris = new List<(Vector3, Vector3, Vector3)>();
            var current = new List<Vector3>(3);
            foreach (var raw in Encoding.ASCII.GetString(bytes).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                if (line.StartsWith("vertex ", StringComparison.OrdinalIgnoreCase))
                {
                    var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 4 &&
                        float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                        float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                        float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                    {
                        current.Add(new Vector3(x, y, z));
                        if (current.Count == 3)
                        {
                            asciiTris.Add((current[0], current[1], current[2]));
                            current.Clear();
                        }
                    }
                }
            }
            return asciiTris;
        }
    }
}
