using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Navigation
{
    /// <summary>
    /// How far the camera should stand to frame a body well, in render units.
    ///
    ///   Sun                      90 units: the inner solar system (Mars is 15 units out, Jupiter 52)
    ///   planet with moons        far enough to show the planet together with the whole orbits of its moons:
    ///                            2.6 times the radius of its moon system (the vertical view then spans about 2.15 of those radii)
    ///   planet without moons     6 planet radii
    ///   moon                     the moon fills a good part of the view and its planet is still in sight:
    ///                            8 moon radii, but at least 1.15 times the DRAWN distance between moon and planet
    ///
    /// The nearest the camera may come is 1.6 radii from the body's surface-centre distance, so the body is never
    /// entered. Display framing only; no physics involved.
    /// </summary>
    public static class FocusFraming
    {
        public const double OverviewDistance = 90.0;
        public const double MaxCameraDistance = 1200.0;

        public static double GoalDistance(CelestialBody body, VisualizationScale scale, SolarSystem system)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (scale == null) throw new ArgumentNullException(nameof(scale));
            if (system == null) throw new ArgumentNullException(nameof(system));

            double radius = scale.RenderRadius(body);

            if (body.Type == BodyType.Star) return OverviewDistance;

            if (body is Moon moon)
            {
                double drawnOffset = scale.RenderOffset(moon, moon.Position - moon.ParentPlanet.Position).Length;
                return Math.Max(Math.Max(radius * 8.0, drawnOffset * 1.15), 0.05);
            }

            if (body is Planet planet && planet.MoonCount > 0)
            {
                return Math.Max(radius * 6.0, scale.MoonSystemRenderRadius(planet, system) * 2.6);
            }

            return Math.Max(radius * 6.0, 0.05);
        }

        public static double MinDistance(CelestialBody body, VisualizationScale scale)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (scale == null) throw new ArgumentNullException(nameof(scale));

            return Math.Max(0.005, scale.RenderRadius(body) * 1.6);
        }
    }
}
