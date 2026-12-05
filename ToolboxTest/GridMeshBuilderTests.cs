namespace ToolboxTest
{
    using System.Collections.Generic;
    using System.Windows.Media.Media3D;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using SEToolbox.Services;
    using VRage;
    using VRage.Game;
    using VRageMath;

    [TestClass]
    public class GridMeshBuilderTests
    {
        [TestMethod, TestCategory("UnitTest")]
        public void BuildCubeGridModel_And_ComputeGridBounds_GenerateValid3DMesh()
        {
            var grid = new MyObjectBuilder_CubeGrid
            {
                EntityId = 777,
                DisplayName = "Test Corvette",
                GridSizeEnum = MyCubeSize.Large,
                CubeBlocks = new List<MyObjectBuilder_CubeBlock>
                {
                    new MyObjectBuilder_CubeBlock { EntityId = 1, Min = new SerializableVector3I(0, 0, 0) },
                    new MyObjectBuilder_CubeBlock { EntityId = 2, Min = new SerializableVector3I(2, 1, 0) },
                },
            };

            var bounds = GridMeshBuilder.ComputeGridBounds(grid);
            Assert.AreEqual(7.5, bounds.SizeX, 1e-4);
            Assert.AreEqual(5.0, bounds.SizeY, 1e-4);
            Assert.AreEqual(2.5, bounds.SizeZ, 1e-4);

            var model = GridMeshBuilder.BuildCubeGridModel(grid);
            Assert.IsTrue(model.IsFrozen);
            Assert.AreEqual(1, model.Children.Count);
            var gm = model.Children[0] as GeometryModel3D;
            Assert.IsNotNull(gm);
            var mesh = gm.Geometry as MeshGeometry3D;
            Assert.IsNotNull(mesh);
            Assert.AreEqual(48, mesh.Positions.Count);
            Assert.AreEqual(72, mesh.TriangleIndices.Count);
        }

        [TestMethod, TestCategory("UnitTest")]
        public void BuildCubeGridModel_CullsInteriorFacesOnSolid2x2x2Grid()
        {
            var blocks = new List<MyObjectBuilder_CubeBlock>();
            long id = 1;
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                    for (int z = 0; z < 2; z++)
                        blocks.Add(new MyObjectBuilder_CubeBlock { EntityId = id++, Min = new SerializableVector3I(x, y, z) });

            var grid = new MyObjectBuilder_CubeGrid
            {
                EntityId = 888,
                GridSizeEnum = MyCubeSize.Large,
                CubeBlocks = blocks,
            };

            var model = GridMeshBuilder.BuildCubeGridModel(grid);
            var mesh = ((GeometryModel3D)model.Children[0]).Geometry as MeshGeometry3D;
            Assert.IsNotNull(mesh);
            // 2x2x2 solid cube has 24 exposed faces (4 per side * 6 sides), not 48!
            Assert.AreEqual(24 * 4, mesh.Positions.Count);
            Assert.AreEqual(24 * 6, mesh.TriangleIndices.Count);

            var wire = GridMeshBuilder.BuildCubeGridWireframe(grid);
            Assert.IsTrue(wire.IsFrozen);
        }
    }
}
