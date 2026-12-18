using System;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Data
{
    /// <summary>
    /// Sanity checks on the reference data. Values are compared with well-known published numbers
    /// and with each other (Kepler's third law links a planet's distance to its year), which catches
    /// typing errors in any single entry.
    /// </summary>
    public class SolarSystemDataTests
    {
        private static readonly string[] ExpectedOrder =
            { "Mercury", "Venus", "Earth", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune" };

        [Fact]
        public void ThereAreEightPlanets_InOrderFromTheSun()
        {
            Assert.Equal(8, SolarSystemData.Planets.Count);
            for (int i = 0; i < ExpectedOrder.Length; i++)
            {
                Assert.Equal(ExpectedOrder[i], SolarSystemData.Planets[i].Name);
            }
        }

        [Fact]
        public void EveryValueIsPhysicallyValid()
        {
            foreach (PlanetData p in SolarSystemData.Planets)
            {
                Assert.True(p.MassKg > 0.0 && p.MeanRadiusMetres > 0.0, p.Name + ": mass and radius positive");
                Assert.True(p.RotationPeriodSeconds > 0.0, p.Name + ": rotation period is a positive magnitude");
                Assert.True(p.SiderealOrbitalPeriodDays > 0.0, p.Name + ": orbital period positive");
                Assert.True(p.AxialTiltDegrees >= 0.0 && p.AxialTiltDegrees <= 180.0, p.Name + ": tilt in 0..180 degrees");
                Assert.True(p.Eccentricity >= 0.0 && p.Eccentricity < 1.0, p.Name + ": bound orbit");
                Assert.True(p.Orbit.SemiMajorAxisAu > 0.0, p.Name + ": semi-major axis positive");
            }
        }

        [Fact]
        public void Distances_AndYears_IncreaseOutwardFromTheSun()
        {
            for (int i = 1; i < SolarSystemData.Planets.Count; i++)
            {
                PlanetData inner = SolarSystemData.Planets[i - 1];
                PlanetData outer = SolarSystemData.Planets[i];
                Assert.True(outer.Orbit.SemiMajorAxisAu > inner.Orbit.SemiMajorAxisAu, outer.Name + " is farther than " + inner.Name);
                Assert.True(outer.SiderealOrbitalPeriodDays > inner.SiderealOrbitalPeriodDays, outer.Name + " has a longer year than " + inner.Name);
            }
        }

        [Fact]
        public void Planets_HaveDistinctSizes_MatchingWellKnownValues()
        {
            Approx.Relative(5.972e24, Planet("Earth").MassKg, 0.001, "Earth mass");
            Approx.Relative(1.898e27, Planet("Jupiter").MassKg, 0.001, "Jupiter mass");
            Approx.Relative(3.301e23, Planet("Mercury").MassKg, 0.001, "Mercury mass");
            Approx.Relative(6.371e6, Planet("Earth").MeanRadiusMetres, 0.001, "Earth radius");
            Approx.Relative(6.9911e7, Planet("Jupiter").MeanRadiusMetres, 0.001, "Jupiter radius");
            Approx.Relative(2.4394e6, Planet("Mercury").MeanRadiusMetres, 0.001, "Mercury radius");
            Approx.Relative(1.9884e30, SolarSystemData.Sun.MassKg, 0.001, "Sun mass");
            Approx.Relative(6.957e8, SolarSystemData.Sun.MeanRadiusMetres, 0.001, "Sun radius");
        }

        [Fact]
        public void KeplersThirdLaw_LinksEachDistanceToItsPublishedYear()
        {
            // The period computed from a and the Sun's mass must match the separately published sidereal
            // period. The tolerance is loose enough for the real attraction of the inner planets (up to
            // 0.07% for Neptune) and tight enough to catch any mistyped distance or period.
            foreach (PlanetData p in SolarSystemData.Planets)
            {
                double mu = PhysicsConstants.GravitationalConstant * (SolarSystemData.Sun.MassKg + p.MassKg);
                double keplerPeriodDays = OrbitalMechanics.Period(mu, p.Orbit.SemiMajorAxisMetres) / PhysicsConstants.SecondsPerDay;

                Approx.Relative(p.SiderealOrbitalPeriodDays, keplerPeriodDays, 1.5e-3, p.Name + " year from Kepler's third law");
            }
        }

        [Fact]
        public void VenusAndUranus_SpinBackwards_TheOthersSpinForwards()
        {
            foreach (PlanetData p in SolarSystemData.Planets)
            {
                bool retrograde = p.Name == "Venus" || p.Name == "Uranus";
                Assert.True(retrograde ? p.AxialTiltDegrees > 90.0 : p.AxialTiltDegrees < 90.0, p.Name + " tilt " + p.AxialTiltDegrees);
            }
        }

        [Fact]
        public void RotationPeriods_MatchFamiliarValues()
        {
            Approx.Relative(86164.1, Planet("Earth").RotationPeriodSeconds, 0.001, "Earth sidereal day");
            Approx.Relative(9.925 * 3600.0, Planet("Jupiter").RotationPeriodSeconds, 0.001, "Jupiter day");
            Approx.Relative(58.646 * 86400.0, Planet("Mercury").RotationPeriodSeconds, 0.001, "Mercury day");
        }

        [Fact]
        public void ToKeplerElements_DerivesMeanAnomalyAndArgumentFromTheTabulatedLongitudes()
        {
            // Mars: M = L - longitude of perihelion, omega = longitude of perihelion - longitude of node.
            KeplerElements mars = Planet("Mars").Orbit.ToKeplerElements();

            Approx.Absolute(19.39020, mars.MeanAnomaly * 180.0 / Math.PI, 1e-4, "mean anomaly (degrees)");
            Approx.Absolute(-73.50317, mars.ArgumentOfPeriapsis * 180.0 / Math.PI, 1e-4, "argument of periapsis (degrees)");
            Approx.Relative(1.52371034 * PhysicsConstants.AstronomicalUnit, mars.SemiMajorAxis, 1e-12, "semi-major axis in metres");
            Approx.Absolute(1.84969142 * Math.PI / 180.0, mars.Inclination, 1e-12, "inclination in radians");
        }

        [Fact]
        public void PerihelionAndAphelion_FollowFromTheSemiMajorAxisAndEccentricity()
        {
            OrbitData mercury = Planet("Mercury").Orbit;

            Approx.Relative(0.30750, mercury.PerihelionMetres / PhysicsConstants.AstronomicalUnit, 1e-4, "Mercury perihelion (AU)");
            Approx.Relative(0.46670, mercury.AphelionMetres / PhysicsConstants.AstronomicalUnit, 1e-4, "Mercury aphelion (AU)");
        }

        private static PlanetData Planet(string name)
        {
            foreach (PlanetData p in SolarSystemData.Planets)
            {
                if (p.Name == name) return p;
            }

            throw new ArgumentException(name);
        }
    }
}
