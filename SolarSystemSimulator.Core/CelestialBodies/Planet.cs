using System;
using System.Collections.Generic;

namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>A planet orbiting a star and (optionally) hosting moons.</summary>
    public sealed class Planet : CelestialBody
    {
        private readonly List<Moon> _moons = new List<Moon>();

        /// <param name="star">The star this planet orbits. May be null for stand-alone tests.</param>
        public Planet(string name, double mass, double radius, BodyColor color, Star star = null)
            : base(name, BodyType.Planet, mass, radius, color, star)
        {
        }

        /// <summary>Moons registered with this planet (filled automatically by the <see cref="Moon"/> constructor).</summary>
        public IReadOnlyList<Moon> Moons => _moons;

        public int MoonCount => _moons.Count;

        internal void AddMoon(Moon moon)
        {
            if (moon == null) throw new ArgumentNullException(nameof(moon));
            _moons.Add(moon);
        }
    }
}
