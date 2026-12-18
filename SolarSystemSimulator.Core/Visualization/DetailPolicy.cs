using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Decides whether the extras drawn on top of a body (its label, trail, orbit curve and arrows) are shown.
    ///
    /// The Sun and planets always qualify. A moon qualifies only when the camera is close to its planet (see
    /// <see cref="VisualizationScale.MoonDetailVisible"/>): seen from far away the moon systems collapse onto their
    /// planets and 18 labels and orbit curves would pile up into an unreadable smear. The exception is an ISOLATED
    /// planet (see <see cref="IsolationFilter"/>): when the user asked to study one planet and its moons, its moons'
    /// extras stay visible at any distance.
    ///
    /// Display policy only; it never touches the physics.
    /// </summary>
    public sealed class DetailPolicy
    {
        private readonly VisualizationScale _scale;
        private readonly IsolationFilter _isolation;
        private readonly Dictionary<Planet, double> _moonSystemRadius = new Dictionary<Planet, double>();

        public DetailPolicy(SolarSystem system, VisualizationScale scale, IsolationFilter isolation)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            _scale = scale ?? throw new ArgumentNullException(nameof(scale));
            _isolation = isolation ?? throw new ArgumentNullException(nameof(isolation));

            foreach (Planet planet in system.Planets)
            {
                _moonSystemRadius[planet] = scale.MoonSystemRenderRadius(planet, system);
            }
        }

        /// <summary>True if the body's label, trail, orbit curve and arrows should be drawn for a camera at this render-space position.</summary>
        public bool IsDetailVisible(CelestialBody body, Vector3d cameraRenderPosition)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (!(body is Moon moon)) return true;

            Planet planet = moon.ParentPlanet;
            if (_isolation.IsActive && ReferenceEquals(_isolation.Isolated, planet)) return true;

            double distance = (cameraRenderPosition - _scale.RenderPosition(planet)).Length;
            return VisualizationScale.MoonDetailVisible(distance, _moonSystemRadius[planet]);
        }
    }
}
