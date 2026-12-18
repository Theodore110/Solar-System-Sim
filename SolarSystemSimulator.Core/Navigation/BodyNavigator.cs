using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Trajectories;

namespace SolarSystemSimulator.Navigation
{
    /// <summary>
    /// Answers "which body next?" for the keyboard shortcuts. Bodies are identified by their index in the physics world
    /// (Sun first, then the planets in order from the Sun, then the moons), which is also the index every renderer uses.
    ///
    ///   * <see cref="NextVisible"/>: Tab and Shift+Tab, through every shown body.
    ///   * <see cref="PlanetIndexByNumber"/>: the keys 0 (Sun) and 1 to 8 (Mercury to Neptune).
    ///   * <see cref="NextInSystem"/>: the moon-tracking keys, cycling through a planet and its moons.
    ///   * <see cref="ParentPlanetIndex"/>: back from a moon to its planet.
    /// </summary>
    public sealed class BodyNavigator
    {
        private readonly SolarSystem _system;
        private readonly IReadOnlyList<CelestialBody> _bodies;
        private readonly Dictionary<CelestialBody, int> _indices = new Dictionary<CelestialBody, int>();

        public BodyNavigator(SolarSystem system)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
            _bodies = system.World.Bodies;
            for (int i = 0; i < _bodies.Count; i++) _indices[_bodies[i]] = i;
        }

        public int Count => _bodies.Count;

        public CelestialBody GetBody(int index)
        {
            if (index < 0 || index >= _bodies.Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _bodies[index];
        }

        /// <summary>The index of a body in the physics world.</summary>
        public int IndexOf(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (!_indices.TryGetValue(body, out int index)) throw new ArgumentException("The body is not part of this solar system.", nameof(body));
            return index;
        }

        /// <summary>Index of the Sun for 0, of the n-th planet from the Sun for 1 to 8 (more if more planets exist); -1 for any other number.</summary>
        public int PlanetIndexByNumber(int number)
        {
            if (number == 0) return IndexOf(_system.Sun);
            if (number < 0 || number > _system.Planets.Count) return -1;
            return IndexOf(_system.Planets[number - 1]);
        }

        /// <summary>The planet of a moon, or the planet itself; -1 for the Sun.</summary>
        public int ParentPlanetIndex(int index)
        {
            CelestialBody body = GetBody(index);
            if (body is Moon moon) return IndexOf(moon.ParentPlanet);
            return body is Planet ? index : -1;
        }

        /// <summary>
        /// Steps through the planet system that contains the body: the planet, then its moons in order, then back to the
        /// planet. <paramref name="step"/> is +1 or -1. For the Sun (which has no system) the index is returned unchanged.
        /// </summary>
        public int NextInSystem(int index, int step)
        {
            int planetIndex = ParentPlanetIndex(index);
            if (planetIndex < 0) return index;

            var planet = (Planet)_bodies[planetIndex];
            int length = 1 + planet.MoonCount; // the planet itself plus its moons
            int position = 0;
            if (_bodies[index] is Moon moon)
            {
                for (int m = 0; m < planet.MoonCount; m++)
                {
                    if (ReferenceEquals(planet.Moons[m], moon))
                    {
                        position = m + 1;
                        break;
                    }
                }
            }

            int next = ((position + step) % length + length) % length;
            return next == 0 ? planetIndex : IndexOf(planet.Moons[next - 1]);
        }

        /// <summary>
        /// The next (+1) or previous (-1) body, wrapping around, that the isolation filter shows. Returns the same index
        /// if no other body is visible.
        /// </summary>
        public int NextVisible(int index, int step, IsolationFilter isolation)
        {
            if (isolation == null) throw new ArgumentNullException(nameof(isolation));

            int count = _bodies.Count;
            for (int k = 1; k <= count; k++)
            {
                int candidate = ((index + step * k) % count + count) % count;
                if (isolation.IsVisible(_bodies[candidate])) return candidate;
            }

            return index;
        }
    }
}
