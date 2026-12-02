namespace ToolboxTest
{
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using SEToolbox.Support;
    using VRageMath;

    [TestClass]
    public class GpsCoordinateTests
    {
        [TestMethod, TestCategory("UnitTest")]
        public void TryParse_And_Format_RoundTrips()
        {
            const string raw = "GPS:Home Base:1234.5:-678.25:9000.75:#FF75C9F1:";
            Assert.IsTrue(GpsCoordinate.TryParse(raw, out var gps));
            Assert.AreEqual("Home Base", gps.Name);
            Assert.AreEqual(1234.5, gps.Position.X, 1e-6);
            Assert.AreEqual(-678.25, gps.Position.Y, 1e-6);
            Assert.AreEqual(9000.75, gps.Position.Z, 1e-6);

            string formatted = GpsCoordinate.Format(gps.Name, gps.Position, gps.ColorHex);
            Assert.AreEqual(raw, formatted);
        }

        [TestMethod, TestCategory("UnitTest")]
        public void ComputePlanetSnapPosition_PlacesEntityAtSurfacePlusClearance()
        {
            var center = new Vector3D(1000, 2000, 3000);
            var entity = new Vector3D(1000, 2000 + 50000, 3000);
            var snapped = GpsCoordinate.ComputePlanetSnapPosition(entity, center, 60000.0, 150.0);

            Assert.AreEqual(60150.0, Vector3D.Distance(snapped, center), 1e-4);
            Assert.IsTrue(snapped.Y > center.Y);
        }
    }
}
