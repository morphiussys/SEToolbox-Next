namespace SEToolbox.Services
{
    using System;
    using System.Collections.Generic;
    using System.Windows.Media;
    using System.Windows.Media.Media3D;
    using VRage.Game;
    using VRageMath;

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

        public static Model3DGroup BuildCubeGridModel(MyObjectBuilder_CubeGrid grid, int maxBlocks = 40000)
        {
            var group = new Model3DGroup();
            if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
            {
                group.Freeze();
                return group;
            }

            double cell = grid.GridSizeEnum == MyCubeSize.Large ? 2.5 : 0.5;
            var bounds = ComputeGridBounds(grid);
            double cx = bounds.X + bounds.SizeX * 0.5;
            double cy = bounds.Y + bounds.SizeY * 0.5;
            double cz = bounds.Z + bounds.SizeZ * 0.5;

            int stride = Math.Max(1, grid.CubeBlocks.Count / maxBlocks);
            HashSet<Vector3I> occupied = null;
            if (stride == 1)
            {
                occupied = new HashSet<Vector3I>();
                for (int i = 0; i < grid.CubeBlocks.Count; i++)
                {
                    var b = grid.CubeBlocks[i];
                    if (b != null)
                        occupied.Add(new Vector3I(b.Min.X, b.Min.Y, b.Min.Z));
                }
            }

            var mesh = new MeshGeometry3D();
            double s = cell * 0.98;

            for (int i = 0; i < grid.CubeBlocks.Count; i += stride)
            {
                var b = grid.CubeBlocks[i];
                if (b == null) continue;

                int gx = b.Min.X, gy = b.Min.Y, gz = b.Min.Z;
                double x0 = gx * cell - cx;
                double y0 = gy * cell - cy;
                double z0 = gz * cell - cz;

                bool drawBack   = occupied == null || !occupied.Contains(new Vector3I(gx, gy, gz - 1));
                bool drawFront  = occupied == null || !occupied.Contains(new Vector3I(gx, gy, gz + 1));
                bool drawBottom = occupied == null || !occupied.Contains(new Vector3I(gx, gy - 1, gz));
                bool drawTop    = occupied == null || !occupied.Contains(new Vector3I(gx, gy + 1, gz));
                bool drawLeft   = occupied == null || !occupied.Contains(new Vector3I(gx - 1, gy, gz));
                bool drawRight  = occupied == null || !occupied.Contains(new Vector3I(gx + 1, gy, gz));

                if (!drawBack && !drawFront && !drawBottom && !drawTop && !drawLeft && !drawRight)
                    continue;

                AddCulledCube(mesh, x0, y0, z0, s, drawBack, drawFront, drawBottom, drawTop, drawLeft, drawRight);
            }

            mesh.Freeze();
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 50, 66));
            brush.Freeze();
            var mat = new DiffuseMaterial(brush);
            mat.Freeze();
            var model = new GeometryModel3D(mesh, mat) { BackMaterial = mat };
            model.Freeze();
            group.Children.Add(model);
            group.Freeze();
            return group;
        }

        public static Point3DCollection BuildCubeGridWireframe(MyObjectBuilder_CubeGrid grid, int maxBlocks = 8000)
        {
            var points = new Point3DCollection();
            if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
            {
                points.Freeze();
                return points;
            }

            double cell = grid.GridSizeEnum == MyCubeSize.Large ? 2.5 : 0.5;
            var bounds = ComputeGridBounds(grid);
            double cx = bounds.X + bounds.SizeX * 0.5;
            double cy = bounds.Y + bounds.SizeY * 0.5;
            double cz = bounds.Z + bounds.SizeZ * 0.5;

            int stride = Math.Max(1, grid.CubeBlocks.Count / maxBlocks);
            HashSet<Vector3I> occupied = null;
            if (stride == 1)
            {
                occupied = new HashSet<Vector3I>();
                for (int i = 0; i < grid.CubeBlocks.Count; i++)
                {
                    var b = grid.CubeBlocks[i];
                    if (b != null)
                        occupied.Add(new Vector3I(b.Min.X, b.Min.Y, b.Min.Z));
                }
            }

            double s = cell * 0.99;
            for (int i = 0; i < grid.CubeBlocks.Count; i += stride)
            {
                var b = grid.CubeBlocks[i];
                if (b == null) continue;

                int gx = b.Min.X, gy = b.Min.Y, gz = b.Min.Z;
                if (occupied != null &&
                    occupied.Contains(new Vector3I(gx - 1, gy, gz)) &&
                    occupied.Contains(new Vector3I(gx + 1, gy, gz)) &&
                    occupied.Contains(new Vector3I(gx, gy - 1, gz)) &&
                    occupied.Contains(new Vector3I(gx, gy + 1, gz)) &&
                    occupied.Contains(new Vector3I(gx, gy, gz - 1)) &&
                    occupied.Contains(new Vector3I(gx, gy, gz + 1)))
                {
                    continue;
                }

                AddWireCube(points, gx * cell - cx, gy * cell - cy, gz * cell - cz, s);
            }

            points.Freeze();
            return points;
        }

        private static void AddQuad(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2, Point3D p3)
        {
            int b = mesh.Positions.Count;
            mesh.Positions.Add(p0);
            mesh.Positions.Add(p1);
            mesh.Positions.Add(p2);
            mesh.Positions.Add(p3);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(b + 1);
            mesh.TriangleIndices.Add(b + 2);
            mesh.TriangleIndices.Add(b);
            mesh.TriangleIndices.Add(b + 2);
            mesh.TriangleIndices.Add(b + 3);
        }

        private static void AddCulledCube(
            MeshGeometry3D mesh, double x, double y, double z, double s,
            bool back, bool front, bool bottom, bool top, bool left, bool right)
        {
            double x1 = x + s, y1 = y + s, z1 = z + s;
            var p0 = new Point3D(x, y, z);
            var p1 = new Point3D(x1, y, z);
            var p2 = new Point3D(x1, y1, z);
            var p3 = new Point3D(x, y1, z);
            var p4 = new Point3D(x, y, z1);
            var p5 = new Point3D(x1, y, z1);
            var p6 = new Point3D(x1, y1, z1);
            var p7 = new Point3D(x, y1, z1);

            if (back)   AddQuad(mesh, p0, p3, p2, p1);
            if (front)  AddQuad(mesh, p4, p5, p6, p7);
            if (bottom) AddQuad(mesh, p0, p1, p5, p4);
            if (top)    AddQuad(mesh, p3, p7, p6, p2);
            if (left)   AddQuad(mesh, p0, p4, p7, p3);
            if (right)  AddQuad(mesh, p1, p2, p6, p5);
        }

        private static void AddWireCube(Point3DCollection pts, double x, double y, double z, double s)
        {
            double x1 = x + s, y1 = y + s, z1 = z + s;
            var p0 = new Point3D(x, y, z);
            var p1 = new Point3D(x1, y, z);
            var p2 = new Point3D(x1, y1, z);
            var p3 = new Point3D(x, y1, z);
            var p4 = new Point3D(x, y, z1);
            var p5 = new Point3D(x1, y, z1);
            var p6 = new Point3D(x1, y1, z1);
            var p7 = new Point3D(x, y1, z1);

            pts.Add(p0); pts.Add(p1); pts.Add(p1); pts.Add(p2);
            pts.Add(p2); pts.Add(p3); pts.Add(p3); pts.Add(p0);
            pts.Add(p4); pts.Add(p5); pts.Add(p5); pts.Add(p6);
            pts.Add(p6); pts.Add(p7); pts.Add(p7); pts.Add(p4);
            pts.Add(p0); pts.Add(p4); pts.Add(p1); pts.Add(p5);
            pts.Add(p2); pts.Add(p6); pts.Add(p3); pts.Add(p7);
        }
    }
}
