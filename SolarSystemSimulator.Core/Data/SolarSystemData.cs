using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Data
{
    /// <summary>
    /// Published mean orbital elements of a planet, exactly as tabulated (au and degrees).
    /// Source: E. M. Standish, "Keplerian Elements for Approximate Positions of the Major Planets",
    /// JPL Solar System Dynamics, Table 1 (valid 1800-2050), values at epoch J2000.0, referred to the mean
    /// ecliptic and equinox of J2000. The tabulated rates of change are deliberately NOT used: the
    /// simulation calculates the planets' mutual perturbations itself.
    /// </summary>
    public sealed class OrbitData
    {
        public OrbitData(
            double semiMajorAxisAu, double eccentricity, double inclinationDegrees,
            double meanLongitudeDegrees, double longitudeOfPerihelionDegrees, double longitudeOfAscendingNodeDegrees)
        {
            SemiMajorAxisAu = semiMajorAxisAu;
            Eccentricity = eccentricity;
            InclinationDegrees = inclinationDegrees;
            MeanLongitudeDegrees = meanLongitudeDegrees;
            LongitudeOfPerihelionDegrees = longitudeOfPerihelionDegrees;
            LongitudeOfAscendingNodeDegrees = longitudeOfAscendingNodeDegrees;
        }

        public double SemiMajorAxisAu { get; }
        public double Eccentricity { get; }
        public double InclinationDegrees { get; }

        /// <summary>Mean longitude L = M + longitude of perihelion, at the epoch.</summary>
        public double MeanLongitudeDegrees { get; }

        /// <summary>Longitude of perihelion = longitude of node + argument of perihelion.</summary>
        public double LongitudeOfPerihelionDegrees { get; }

        public double LongitudeOfAscendingNodeDegrees { get; }

        public double SemiMajorAxisMetres => SemiMajorAxisAu * PhysicsConstants.AstronomicalUnit;

        /// <summary>Perihelion distance a(1 - e) in metres.</summary>
        public double PerihelionMetres => SemiMajorAxisMetres * (1.0 - Eccentricity);

        /// <summary>Aphelion distance a(1 + e) in metres.</summary>
        public double AphelionMetres => SemiMajorAxisMetres * (1.0 + Eccentricity);

        /// <summary>Converts the published elements to the form the simulation uses (metres, radians, M and omega derived).</summary>
        public KeplerElements ToKeplerElements()
        {
            double toRadians = Math.PI / 180.0;
            double argumentOfPerihelion = LongitudeOfPerihelionDegrees - LongitudeOfAscendingNodeDegrees;
            double meanAnomaly = MeanLongitudeDegrees - LongitudeOfPerihelionDegrees;

            return new KeplerElements(
                SemiMajorAxisMetres,
                Eccentricity,
                InclinationDegrees * toRadians,
                LongitudeOfAscendingNodeDegrees * toRadians,
                argumentOfPerihelion * toRadians,
                meanAnomaly * toRadians);
        }
    }

    /// <summary>Measured (published) properties of the Sun.</summary>
    public sealed class StarData
    {
        public StarData(
            string name, double massKg, double meanRadiusMetres, double rotationPeriodSeconds,
            double axialTiltDegrees, double luminosityWatts, double effectiveTemperatureKelvin, BodyColor color)
        {
            Name = name;
            MassKg = massKg;
            MeanRadiusMetres = meanRadiusMetres;
            RotationPeriodSeconds = rotationPeriodSeconds;
            AxialTiltDegrees = axialTiltDegrees;
            LuminosityWatts = luminosityWatts;
            EffectiveTemperatureKelvin = effectiveTemperatureKelvin;
            Color = color;
        }

        public string Name { get; }
        public double MassKg { get; }
        public double MeanRadiusMetres { get; }
        public double RotationPeriodSeconds { get; }
        public double AxialTiltDegrees { get; }
        public double LuminosityWatts { get; }
        public double EffectiveTemperatureKelvin { get; }
        public BodyColor Color { get; }
    }

    /// <summary>
    /// Measured (published) properties of a planet. Everything here is reference data to start the
    /// simulation from and to compare the simulated results against; none of it is recomputed.
    /// </summary>
    public sealed class PlanetData
    {
        public PlanetData(
            string name, double massKg, double meanRadiusMetres, double rotationPeriodSeconds,
            double axialTiltDegrees, double siderealOrbitalPeriodDays, BodyColor color, OrbitData orbit)
        {
            Name = name;
            MassKg = massKg;
            MeanRadiusMetres = meanRadiusMetres;
            RotationPeriodSeconds = rotationPeriodSeconds;
            AxialTiltDegrees = axialTiltDegrees;
            SiderealOrbitalPeriodDays = siderealOrbitalPeriodDays;
            Color = color;
            Orbit = orbit;
        }

        public string Name { get; }

        /// <summary>Mass in kilograms.</summary>
        public double MassKg { get; }

        /// <summary>Volumetric mean radius in metres.</summary>
        public double MeanRadiusMetres { get; }

        /// <summary>
        /// Sidereal rotation period in seconds, always positive. The spin direction is given by
        /// <see cref="AxialTiltDegrees"/>: values above 90 degrees (Venus, Uranus) mean retrograde rotation.
        /// </summary>
        public double RotationPeriodSeconds { get; }

        /// <summary>Obliquity: the angle between the spin axis and the orbit normal, in degrees.</summary>
        public double AxialTiltDegrees { get; }

        /// <summary>Reference sidereal orbital period in days, for comparison with the simulated period.</summary>
        public double SiderealOrbitalPeriodDays { get; }

        public BodyColor Color { get; }

        public OrbitData Orbit { get; }

        /// <summary>Reference orbital eccentricity (published, mean).</summary>
        public double Eccentricity => Orbit.Eccentricity;
    }

    /// <summary>
    /// Astronomical reference data for the Sun and the eight planets.
    ///
    /// Sources:
    ///  - Orbital elements: JPL "Keplerian Elements for Approximate Positions of the Major Planets" (Table 1, J2000 epoch).
    ///  - Masses, volumetric mean radii, sidereal rotation and orbital periods: NASA/JPL planetary physical
    ///    parameters (ssd.jpl.nasa.gov/planets/phys_par.html) and NASA planetary fact sheets.
    ///  - Obliquities and the Sun's values: NASA planetary fact sheets.
    ///
    /// Notes and approximations:
    ///  - The orbital entry for "Earth" in the JPL table is the Earth-Moon BARYCENTRE. Until moons are
    ///    added the simulation places Earth itself there.
    ///  - Orbital periods are published in Julian years (365.25 days) and converted to days here.
    ///  - The spin axis is described only by its tilt (see <see cref="CelestialBody.AxialTilt"/>); the real
    ///    pole directions are not modelled, so axis orientation is approximate.
    ///  - To add or change a body, edit this file only: the factory builds the system from it.
    /// </summary>
    public static class SolarSystemData
    {
        private const double SecondsPerHour = 3600.0;
        private const double SecondsPerDay = 86400.0;
        private const double DaysPerJulianYear = 365.25;

        /// <summary>The epoch of the initial conditions: J2000.0 = 2000-01-01 12:00 (Terrestrial Time, treated as UTC).</summary>
        public static readonly DateTime Epoch = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public static readonly StarData Sun = new StarData(
            name: "Sun",
            massKg: 1.9884e30,
            meanRadiusMetres: 695700e3,
            rotationPeriodSeconds: 609.12 * SecondsPerHour, // sidereal, at 16 degrees latitude
            axialTiltDegrees: 7.25,
            luminosityWatts: 3.828e26,
            effectiveTemperatureKelvin: 5772.0,
            color: new BodyColor(255, 214, 102));

        public static readonly IReadOnlyList<PlanetData> Planets = new PlanetData[]
        {
            new PlanetData(
                "Mercury", 0.330103e24, 2439.4e3, 58.6462 * SecondsPerDay, 0.034, 0.2408467 * DaysPerJulianYear,
                new BodyColor(168, 154, 142),
                new OrbitData(0.38709927, 0.20563593, 7.00497902, 252.25032350, 77.45779628, 48.33076593)),

            new PlanetData(
                "Venus", 4.86731e24, 6051.8e3, 243.018 * SecondsPerDay, 177.36, 0.61519726 * DaysPerJulianYear,
                new BodyColor(232, 205, 150),
                new OrbitData(0.72333566, 0.00677672, 3.39467605, 181.97909950, 131.60246718, 76.67984255)),

            new PlanetData(
                "Earth", 5.97217e24, 6371.0084e3, 0.99726968 * SecondsPerDay, 23.44, 1.0000174 * DaysPerJulianYear,
                new BodyColor(64, 112, 204),
                new OrbitData(1.00000261, 0.01671123, -0.00001531, 100.46457166, 102.93768193, 0.0)),

            new PlanetData(
                "Mars", 0.641691e24, 3389.5e3, 1.02595676 * SecondsPerDay, 25.19, 1.8808476 * DaysPerJulianYear,
                new BodyColor(201, 102, 62),
                new OrbitData(1.52371034, 0.09339410, 1.84969142, -4.55343205, -23.94362959, 49.55953891)),

            new PlanetData(
                "Jupiter", 1898.125e24, 69911e3, 0.41354 * SecondsPerDay, 3.13, 11.862615 * DaysPerJulianYear,
                new BodyColor(212, 170, 128),
                new OrbitData(5.20288700, 0.04838624, 1.30439695, 34.39644051, 14.72847983, 100.47390909)),

            new PlanetData(
                "Saturn", 568.317e24, 58232e3, 0.44401 * SecondsPerDay, 26.73, 29.447498 * DaysPerJulianYear,
                new BodyColor(226, 201, 151),
                new OrbitData(9.53667594, 0.05386179, 2.48599187, 49.95424423, 92.59887831, 113.66242448)),

            new PlanetData(
                "Uranus", 86.8099e24, 25362e3, 0.71833 * SecondsPerDay, 97.77, 84.016846 * DaysPerJulianYear,
                new BodyColor(152, 216, 226),
                new OrbitData(19.18916464, 0.04725744, 0.77263783, 313.23810451, 170.95427630, 74.01692503)),

            new PlanetData(
                "Neptune", 102.4092e24, 24622e3, 0.67125 * SecondsPerDay, 28.32, 164.79132 * DaysPerJulianYear,
                new BodyColor(72, 102, 222),
                new OrbitData(30.06992276, 0.00859048, 1.77004347, -55.12002969, 44.96476227, 131.78422574)),
        };

        // ---- Moons -----------------------------------------------------------------------------------------
        //
        // Sources: masses (as GM) and mean radii from the JPL "Planetary Satellite Physical Parameters" table;
        // orbital elements for the Moon, Mars's, Jupiter's and Saturn's moons from the JPL "Planetary Satellite
        // Mean Orbital Parameters" table (epoch J2000.0; the Moon relative to the ecliptic, the others relative to
        // local Laplace planes); orbital elements for Uranus's moons and Triton, and ALL sidereal orbital periods,
        // from the NASA planetary fact sheets (the JPL period column is the anomalistic period, which differs
        // slightly from the sidereal period the simulation measures).
        //
        // Approximations:
        //  - Laplace planes are treated as the parent planet's equatorial plane. For Iapetus the NASA inclination to
        //    Saturn's equator (14.72 degrees) is used because its Laplace plane is tilted about 8 degrees from the
        //    equator.
        //  - The real pole direction of each planet is not modelled (only its tilt), so the azimuth of each moon
        //    system around the planet's polar axis is arbitrary.
        //  - For Miranda, Ariel, Umbriel, Titania, Oberon and Triton the published tables give no starting phase at
        //    the epoch, so node, argument of periapsis and mean anomaly were chosen to spread the moons around
        //    their orbits (AreInitialPhasesPublished = false). Everything else about their orbits is published.
        //  - Moons are treated as spheres and planets as point masses: effects of planetary oblateness (J2) are
        //    absent, so close-in moons differ from reality by a few hundredths of a percent in period.
        //  - Tidal locking is assumed: each moon rotates once per orbit (true for all the moons listed).

        public static readonly IReadOnlyList<MoonData> Moons = new MoonData[]
        {
            // Earth (ecliptic frame)
            new MoonData("Moon", "Earth", 4902.800, 1737.4,
                new MoonOrbitData(384400.0, 0.0554, 5.16, 125.08, 318.15, 135.27),
                ReferencePlane.Ecliptic, 27.3217, true, new BodyColor(176, 176, 172)),

            // Mars
            new MoonData("Phobos", "Mars", 0.0007087, 11.08,
                new MoonOrbitData(9375.0, 0.015, 1.1, 169.2, 216.3, 189.7),
                ReferencePlane.PlanetEquator, 0.31891, true, new BodyColor(140, 124, 110)),
            new MoonData("Deimos", "Mars", 0.0000962, 6.2,
                new MoonOrbitData(23457.0, 0.0, 1.8, 54.3, 0.0, 205.0),
                ReferencePlane.PlanetEquator, 1.26244, true, new BodyColor(152, 138, 124)),

            // Jupiter (the Galilean moons)
            new MoonData("Io", "Jupiter", 5959.91547, 1821.49,
                new MoonOrbitData(421800.0, 0.004, 0.0, 0.0, 49.1, 330.9),
                ReferencePlane.PlanetEquator, 1.769138, true, new BodyColor(232, 208, 96)),
            new MoonData("Europa", "Jupiter", 3202.71210, 1560.80,
                new MoonOrbitData(671100.0, 0.009, 0.5, 184.0, 45.0, 345.4),
                ReferencePlane.PlanetEquator, 3.551181, true, new BodyColor(214, 200, 170)),
            new MoonData("Ganymede", "Jupiter", 9887.83275, 2631.20,
                new MoonOrbitData(1070400.0, 0.001, 0.2, 58.5, 198.3, 324.8),
                ReferencePlane.PlanetEquator, 7.154553, true, new BodyColor(152, 142, 132)),
            new MoonData("Callisto", "Jupiter", 7179.28340, 2410.30,
                new MoonOrbitData(1882700.0, 0.007, 0.3, 309.1, 43.8, 87.4),
                ReferencePlane.PlanetEquator, 16.689017, true, new BodyColor(104, 92, 82)),

            // Saturn
            new MoonData("Enceladus", "Saturn", 7.21037, 252.10,
                new MoonOrbitData(238400.0, 0.005, 0.0, 0.0, 119.5, 57.0),
                ReferencePlane.PlanetEquator, 1.370218, true, new BodyColor(240, 244, 250)),
            new MoonData("Dione", "Saturn", 73.11607, 561.40,
                new MoonOrbitData(377700.0, 0.002, 0.0, 0.0, 116.0, 212.0),
                ReferencePlane.PlanetEquator, 2.736915, true, new BodyColor(204, 204, 200)),
            new MoonData("Rhea", "Saturn", 153.94175, 763.50,
                new MoonOrbitData(527200.0, 0.001, 0.3, 133.7, 44.3, 31.5),
                ReferencePlane.PlanetEquator, 4.517500, true, new BodyColor(192, 192, 186)),
            new MoonData("Titan", "Saturn", 8978.13710, 2574.76,
                new MoonOrbitData(1221900.0, 0.029, 0.3, 78.6, 78.3, 11.7),
                ReferencePlane.PlanetEquator, 15.945421, true, new BodyColor(214, 160, 72)),
            new MoonData("Iapetus", "Saturn", 120.51511, 734.30,
                new MoonOrbitData(3561700.0, 0.028, 14.72, 86.5, 254.5, 74.8),
                ReferencePlane.PlanetEquator, 79.330183, true, new BodyColor(168, 158, 148)),

            // Uranus (equatorial frame; starting phases chosen)
            new MoonData("Miranda", "Uranus", 4.3, 235.8,
                new MoonOrbitData(129900.0, 0.0013, 4.34, 0.0, 0.0, 20.0),
                ReferencePlane.PlanetEquator, 1.413479, false, new BodyColor(172, 172, 178)),
            new MoonData("Ariel", "Uranus", 83.5, 578.9,
                new MoonOrbitData(190900.0, 0.0012, 0.04, 0.0, 0.0, 92.0),
                ReferencePlane.PlanetEquator, 2.520379, false, new BodyColor(192, 192, 192)),
            new MoonData("Umbriel", "Uranus", 85.1, 584.7,
                new MoonOrbitData(266000.0, 0.0039, 0.13, 0.0, 0.0, 164.0),
                ReferencePlane.PlanetEquator, 4.144176, false, new BodyColor(112, 112, 118)),
            new MoonData("Titania", "Uranus", 226.9, 788.9,
                new MoonOrbitData(436300.0, 0.0011, 0.08, 0.0, 0.0, 236.0),
                ReferencePlane.PlanetEquator, 8.705867, false, new BodyColor(172, 162, 152)),
            new MoonData("Oberon", "Uranus", 205.3, 761.4,
                new MoonOrbitData(583500.0, 0.0014, 0.07, 0.0, 0.0, 308.0),
                ReferencePlane.PlanetEquator, 13.463234, false, new BodyColor(142, 128, 118)),

            // Neptune (retrograde: inclination above 90 degrees to Neptune's equator; starting phase chosen)
            new MoonData("Triton", "Neptune", 1428.49546, 1352.60,
                new MoonOrbitData(354760.0, 0.000016, 157.345, 0.0, 0.0, 0.0),
                ReferencePlane.PlanetEquator, 5.876854, false, new BodyColor(206, 192, 192)),
        };

        /// <summary>The moons of a planet (case-insensitive name), nearest first. Empty for Mercury and Venus.</summary>
        public static IReadOnlyList<MoonData> MoonsOf(string planetName)
        {
            if (planetName == null) throw new ArgumentNullException(nameof(planetName));

            var result = new List<MoonData>();
            foreach (MoonData moon in Moons)
            {
                if (string.Equals(moon.ParentName, planetName, StringComparison.OrdinalIgnoreCase)) result.Add(moon);
            }

            result.Sort((a, b) => a.Orbit.SemiMajorAxisKm.CompareTo(b.Orbit.SemiMajorAxisKm));
            return result;
        }
    }
}
