namespace SEToolbox.Support
{
    using System;
    using System.Globalization;
    using VRageMath;

    /// <summary>
    /// Parses and formats Space Engineers GPS strings (<c>GPS:Name:X:Y:Z:#Color:</c>)
    /// and computes safe above-surface planet snap coordinates.
    /// </summary>
    public sealed class GpsCoordinate
    {
        public string Name { get; set; }
        public Vector3D Position { get; set; }
        public string ColorHex { get; set; }

        public static bool TryParse(string text, out GpsCoordinate gps)
        {
            gps = null;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string trimmed = text.Trim();
            if (!trimmed.StartsWith("GPS:", StringComparison.OrdinalIgnoreCase))
                return false;

            string[] parts = trimmed.Split(':');
            if (parts.Length < 5)
                return false;

            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                !double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double z))
            {
                return false;
            }

            if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z) ||
                double.IsInfinity(x) || double.IsInfinity(y) || double.IsInfinity(z))
            {
                return false;
            }

            gps = new GpsCoordinate
            {
                Name = string.IsNullOrWhiteSpace(parts[1]) ? "GPS" : parts[1],
                Position = new Vector3D(x, y, z),
                ColorHex = parts.Length >= 6 && !string.IsNullOrWhiteSpace(parts[5]) ? parts[5] : "#FF75C9F1",
            };
            return true;
        }

        public static string Format(string name, Vector3D position, string colorHex = "#FF75C9F1")
        {
            string safeName = string.IsNullOrWhiteSpace(name) ? "Waypoint" : name.Replace(":", "_");
            return string.Format(
                CultureInfo.InvariantCulture,
                "GPS:{0}:{1:0.##}:{2:0.##}:{3:0.##}:{4}:",
                safeName, position.X, position.Y, position.Z, colorHex);
        }

        public static Vector3D ComputePlanetSnapPosition(
            Vector3D entityPos,
            Vector3D planetCenter,
            double planetRadiusMeters,
            double clearanceMeters = 150.0)
        {
            double targetRadius = Math.Max(1.0, planetRadiusMeters) + Math.Max(0.0, clearanceMeters);
            Vector3D dir = entityPos - planetCenter;
            double len = dir.Length();
            if (len < 1e-6)
                dir = Vector3D.Up;
            else
                dir /= len;

            return planetCenter + dir * targetRadius;
        }
    }
}
