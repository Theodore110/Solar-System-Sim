using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Data
{
    /// <summary>The plane that a moon's published orbital angles (inclination, node) are measured from.</summary>
    public enum ReferencePlane
    {
        /// <summary>The ecliptic: the plane of the planet's own orbit around the Sun (used for Earth's Moon).</summary>
        Ecliptic,

        /// <summary>
        /// The parent planet's equatorial plane. Published values for most moons refer to a local "Laplace
        /// plane", which lies very close to the planet's equator for the regular, close-in moons, so the
        /// equator is used instead. This is an approximation (see <see cref="SolarSystemData"/>).
        /// </summary>
        PlanetEquator
    }

    /// <summary>
    /// A moon's published mean orbital elements (km and degrees), measured from <see cref="ReferencePlane"/>
    /// and relative to its parent planet.
    /// </summary>
    public sealed class MoonOrbitData
    {
        public MoonOrbitData(
            double semiMajorAxisKm, double eccentricity, double inclinationDegrees,
            double longitudeOfAscendingNodeDegrees, double argumentOfPeriapsisDegrees, double meanAnomalyDegrees)
        {
            SemiMajorAxisKm = semiMajorAxisKm;
            Eccentricity = eccentricity;
            InclinationDegrees = inclinationDegrees;
            LongitudeOfAscendingNodeDegrees = longitudeOfAscendingNodeDegrees;
            ArgumentOfPeriapsisDegrees = argumentOfPeriapsisDegrees;
            MeanAnomalyDegrees = meanAnomalyDegrees;
        }

        public double SemiMajorAxisKm { get; }
        public double Eccentricity { get; }

        /// <summary>Inclination in degrees. Above 90 means the moon orbits against its planet's spin (retrograde).</summary>
        public double InclinationDegrees { get; }

        public double LongitudeOfAscendingNodeDegrees { get; }
        public double ArgumentOfPeriapsisDegrees { get; }
        public double MeanAnomalyDegrees { get; }

        public double SemiMajorAxisMetres => SemiMajorAxisKm * 1000.0;

        public KeplerElements ToKeplerElements()
        {
            double toRadians = Math.PI / 180.0;
            return new KeplerElements(
                SemiMajorAxisMetres,
                Eccentricity,
                InclinationDegrees * toRadians,
                LongitudeOfAscendingNodeDegrees * toRadians,
                ArgumentOfPeriapsisDegrees * toRadians,
                MeanAnomalyDegrees * toRadians);
        }
    }

    /// <summary>
    /// Measured (published) properties of a natural satellite: reference data to start the simulation from
    /// and to compare the simulated results against.
    /// </summary>
    public sealed class MoonData
    {
        private const double KilometresCubedToMetresCubed = 1.0e9;

        public MoonData(
            string name, string parentName, double gmKm3PerS2, double meanRadiusKm,
            MoonOrbitData orbit, ReferencePlane plane, double siderealOrbitalPeriodDays,
            bool areInitialPhasesPublished, BodyColor color)
        {
            Name = name;
            ParentName = parentName;
            GmKm3PerS2 = gmKm3PerS2;
            MeanRadiusMetres = meanRadiusKm * 1000.0;
            Orbit = orbit;
            Plane = plane;
            SiderealOrbitalPeriodDays = siderealOrbitalPeriodDays;
            AreInitialPhasesPublished = areInitialPhasesPublished;
            Color = color;
        }

        public string Name { get; }

        /// <summary>Name of the planet this moon orbits, as in <see cref="PlanetData.Name"/>.</summary>
        public string ParentName { get; }

        /// <summary>
        /// Gravitational parameter GM in km^3/s^2 as published. Moons are measured through their pull, so GM is
        /// known far more precisely than the mass in kilograms; the mass is derived from it.
        /// </summary>
        public double GmKm3PerS2 { get; }

        /// <summary>Mass in kilograms: GM / G.</summary>
        public double MassKg => GmKm3PerS2 * KilometresCubedToMetresCubed / PhysicsConstants.GravitationalConstant;

        public double MeanRadiusMetres { get; }

        public MoonOrbitData Orbit { get; }

        public ReferencePlane Plane { get; }

        /// <summary>Published sidereal orbital period in days (always positive; Triton's orbit is retrograde).</summary>
        public double SiderealOrbitalPeriodDays { get; }

        public double SiderealOrbitalPeriodSeconds => SiderealOrbitalPeriodDays * PhysicsConstants.SecondsPerDay;

        /// <summary>
        /// True when the starting angles (node, argument of periapsis, mean anomaly) come from a published epoch.
        /// False when they were chosen to spread the moons around their orbits (the size, shape, tilt and period
        /// of the orbit are still the published ones).
        /// </summary>
        public bool AreInitialPhasesPublished { get; }

        public BodyColor Color { get; }

        public double Eccentricity => Orbit.Eccentricity;

        public bool IsRetrograde => Orbit.InclinationDegrees > 90.0;
    }
}
