using System;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Trajectories
{
    /// <summary>
    /// "Show only this planet and its moons." While a planet is isolated, only that planet, its moons and the Sun (which
    /// lights the scene) are visible; everything else - other planets, their moons, trails and labels - is hidden.
    /// Isolating a moon isolates its planet's system. This is purely a display choice: the physics keeps simulating all
    /// bodies and their mutual gravity.
    /// </summary>
    public sealed class IsolationFilter
    {
        public bool IsActive { get; private set; }

        /// <summary>The planet whose system is shown, or null when nothing is isolated.</summary>
        public Planet Isolated { get; private set; }

        /// <summary>Isolates the system of a planet or moon. Does nothing for the Sun (it has no system of its own).</summary>
        public void Isolate(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            Planet planet = body as Planet ?? (body as Moon)?.ParentPlanet;
            if (planet == null) return;

            Isolated = planet;
            IsActive = true;
        }

        public void Clear()
        {
            Isolated = null;
            IsActive = false;
        }

        /// <summary>Whether a body is to be drawn under the current filter.</summary>
        public bool IsVisible(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (!IsActive) return true;
            if (body.Type == BodyType.Star) return true;
            if (ReferenceEquals(body, Isolated)) return true;

            return body is Moon moon && ReferenceEquals(moon.ParentPlanet, Isolated);
        }
    }
}
