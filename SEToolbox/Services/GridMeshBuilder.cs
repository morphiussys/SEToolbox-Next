namespace SEToolbox.Services
{
    using System;
    using System.Collections.Generic;
    using System.Windows.Media;
    using System.Windows.Media.Media3D;
    using Sandbox.Common.ObjectBuilders;
    using VRage.Game;

    public static class GridMeshBuilder
    {
        public static Rect3D ComputeGridBounds(MyObjectBuilder_CubeGrid grid)
        {
            if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
                return Rect3D.Empty;

            double cell = grid.GridSizeEnum == MyCubeSize.Large ? 2.5 : 0.5;
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;

            foreach (var b in grid.CubeBlocks)
            {
                if (b == null) continue;
                if (b.Min.X < minX) minX = b.Min.X;
                if (b.Min.Y < minY) minY = b.Min.Y;
                if (b.Min.Z < minZ) minZ = b.Min.Z;
                if (b.Min.X > maxX) maxX = b.Min.X;
                if (b.Min.Y > maxY) maxY = b.Min.Y;
                if (b.Min.Z > maxZ) maxZ = b.Min.Z;
            }

            return new Rect3D(
                minX * cell,
                minY * cell,
                minZ * cell,
                (maxX - minX + 1) * cell,
                (maxY - minY + 1) * cell,
                (maxZ - minZ + 1) * cell);
        }

        public static Model3DGroup BuildCubeGridModel(MyObjectBuilder_CubeGrid grid, int maxBlocks = 20000)
        {
            var group = new Model3DGroup();
            if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
                return group;

            double cell = grid.GridSizeEnum == MyCubeSize.Large ? 2.5 : 0.5;
            var bounds = ComputeGridBounds(grid);
            double cx = bounds.X + bounds.SizeX * 0.5;
            double cy = bounds.Y + bounds.SizeY * 0.5;
            double cz = bounds.Z + bounds.SizeZ * 0.5;

            var mesh = new MeshGeometry3D();
            int stride = Math.Max(1, grid.CubeBlocks.Count / maxBlocks);
            int half = 0;

            for (int i = 0; i < grid.CubeBlocks.Count; i += stride)
            {
                var b = grid.CubeBlocks[i];
                if (b == null) continue;

                double x0 = b.Min.X * cell - cx;
                double y0 = b.Min.Y * cell - cy;
                double z0 = b.Min.Z * cell - cz;
                AddCube(mesh, x0, y0, z0, cell * 0.96);
                half++;
            }

            var mat = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(110, 165, 225)));
            var model = new GeometryModel3D(mesh, mat) { BackMaterial = mat };
            group.Children.Add(model);
            return group;
        }

        private static void AddCube(MeshGeometry3D mesh, double x, double y, double z, double size)
        {
            int b = mesh.Positions.Count;
            double x1 = x + size, y1 = y + size, z1 = z + size;

            mesh.Positions.Add(new Point3D(x, y, z));   // 0
            mesh.Positions.Add(new Point3D(x1, y, z));  // 1
            mesh.Positions.Add(new Point3D(x1, y1, z)); // 2
            mesh.Positions.Add(new Point3D(x, y1, z));  // 3
            mesh.Positions.Add(new Point3D(x, y, z1));  // 4
            mesh.Positions.Add(new Point3D(x1, y, z1)); // 5
            mesh.Positions.Add(new Point3D(x1, y1, z1));// 6
            mesh.Positions.Add(new Point3D(x, y1, z1)); // 7

            int[] idx =
            {
                0, 2, 1, 0, 3, 2, // back
                4, 5, 6, 4, 6, 7, // front
                0, 1, 5, 0, 5, 4, // bottom
                3, 7, 6, 3, 6, 2, // top
                0, 4, 7, 0, 7, 3, // left
                1, 2, 6, 1, 6, 5, // right
            };
            for (int i = 0; i < idx.Length; i++)
                mesh.TriangleIndices.Add(b + idx[i]);
        }
    }
}
