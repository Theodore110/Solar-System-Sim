using System;
using System.Collections.Generic;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>
    /// A built solar system: the physics world plus convenient access to the Sun, the planets, their moons and
    /// the reference (published) data each one was created from. Created by <see cref="SolarSystemFactory"/>.
    /// </summary>
    public sealed class SolarSystem
    {
        private readonly Dictionary<string, PlanetData> _referenceData;
        private readonly Dictionary<string, MoonData> _moonReferenceData;
        private readonly List<Planet> _planets;
        private readonly List<Moon> _moons;

        internal SolarSystem(
            PhysicsWorld world, Star sun, StarData sunData, List<Planet> planets,
            Dictionary<string, PlanetData> referenceData, DateTime epoch,
            List<Moon> moons, Dictionary<string, MoonData> moonReferenceData)
        {
            World = world;
            Sun = sun;
            SunData = sunData;
            _planets = planets;
            _referenceData = referenceData;
            Epoch = epoch;
            _moons = moons;
            _moonReferenceData = moonReferenceData;
        }

        public PhysicsWorld World { get; }

        public Star Sun { get; }

        public StarData SunData { get; }

        /// <summary>The planets in order of distance from the Sun.</summary>
        public IReadOnlyList<Planet> Planets => _planets;

        /// <summary>
        /// Every moon in the system, grouped by planet (planets in order from the Sun, each planet's moons nearest first).
        /// Empty if the system was created without moons.
        /// </summary>
        public IReadOnlyList<Moon> Moons => _moons;

        /// <summary>The date at which the simulation clock reads zero.</summary>
        public DateTime Epoch { get; }

        /// <summary>The simulated calendar date for the current simulation clock.</summary>
        public DateTime CurrentDate => Epoch.AddSeconds(World.ElapsedSeconds);

        /// <summary>Finds a planet by name (case-insensitive).</summary>
        public Planet GetPlanet(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            foreach (Planet planet in _planets)
            {
                if (string.Equals(planet.Name, name, StringComparison.OrdinalIgnoreCase)) return planet;
            }

            throw new ArgumentException("There is no planet named '" + name + "'.", nameof(name));
        }

        /// <summary>Finds a moon by name (case-insensitive).</summary>
        public Moon GetMoon(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            foreach (Moon moon in _moons)
            {
                if (string.Equals(moon.Name, name, StringComparison.OrdinalIgnoreCase)) return moon;
            }

            throw new ArgumentException("There is no moon named '" + name + "'.", nameof(name));
        }

        /// <summary>The published reference data (orbital period, eccentricity, ...) for a planet.</summary>
        public PlanetData GetReferenceData(Planet planet)
        {
            if (planet == null) throw new ArgumentNullException(nameof(planet));
            if (!_referenceData.TryGetValue(planet.Name, out PlanetData data))
                throw new ArgumentException("'" + planet.Name + "' was not created from the solar system data.", nameof(planet));
            return data;
        }

        /// <summary>The published reference data (orbital period, elements, ...) for a moon.</summary>
        public MoonData GetMoonData(Moon moon)
        {
            if (moon == null) throw new ArgumentNullException(nameof(moon));
            if (!_moonReferenceData.TryGetValue(moon.Name, out MoonData data))
                throw new ArgumentException("'" + moon.Name + "' was not created from the solar system data.", nameof(moon));
            return data;
        }
    }
}
