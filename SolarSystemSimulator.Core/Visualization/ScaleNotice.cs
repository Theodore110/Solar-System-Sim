using System;
using System.Collections.Generic;
using System.Globalization;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Trajectories;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Text that tells the user how the picture differs from reality for the selected body: bodies are drawn larger
    /// than their true size, and moon distances are compressed. The numbers are computed from the same
    /// <see cref="VisualizationScale"/> that draws the picture, so the notice cannot drift out of step with it.
    /// ASCII only, so the built-in font can show it.
    /// </summary>
    public static class ScaleNotice
    {
        /// <summary>How many times larger than its true size (on the same distance scale) a body is drawn.</summary>
        public static double SizeEnlargement(CelestialBody body, VisualizationScale scale)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (scale == null) throw new ArgumentNullException(nameof(scale));

            return scale.RenderRadius(body) / scale.ToRenderLength(body.Radius);
        }

        public static IReadOnlyList<string> Lines(CelestialBody body, VisualizationScale scale)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (scale == null) throw new ArgumentNullException(nameof(scale));

            var lines = new List<string>(3);
            lines.Add("SCALE: " + body.Name + " is drawn " + Times(SizeEnlargement(body, scale)) + " larger than its true size");

            if (body is Moon moon)
            {
                Planet planet = moon.ParentPlanet;
                double trueDistance = (moon.Position - planet.Position).Length;
                double drawnDistance = scale.RenderOffset(moon, moon.Position - planet.Position).Length;
                double trueRadii = trueDistance / planet.Radius;
                double drawnRadii = drawnDistance / scale.RenderRadius(planet);

                lines.Add(
                    "distance from " + planet.Name + " is compressed: true " +
                    trueRadii.ToString("F1", CultureInfo.InvariantCulture) + " planet radii (" + OrbitReport.FormatDistance(trueDistance) +
                    "), drawn " + drawnRadii.ToString("F1", CultureInfo.InvariantCulture) + " radii");
                lines.Add("direction, orbit shape and speed are as simulated");
            }
            else
            {
                lines.Add("distances between the Sun and planets are to scale");
            }

            return lines;
        }

        private static string Times(double factor)
        {
            return (factor < 10.0 ? factor.ToString("F1", CultureInfo.InvariantCulture) : factor.ToString("F0", CultureInfo.InvariantCulture)) + "x";
        }
    }
}
