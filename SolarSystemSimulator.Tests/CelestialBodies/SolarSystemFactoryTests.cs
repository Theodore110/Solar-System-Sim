using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.CelestialBodies
{
    /// <summary>Initial conditions produced by the factory (no time stepping needed for these).</summary>
    public class SolarSystemFactoryTests
    {
        private const double AU = PhysicsConstants.AstronomicalUnit;

        [Fact]
        public void Create_BuildsTheSunAndEightPlanetsInOnePhysicsWorld()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);

            Assert.Equal(9, system.World.Bodies.Count);
            Assert.Same(system.Sun, system.World.Bodies[0]);
            Assert.Equal(8, system.Planets.Count);
            Assert.Equal("Sun", system.Sun.Name);
            Assert.Equal(BodyType.Star, system.Sun.Type);
            for (int i = 0; i < 8; i++)
            {
                Assert.Same(system.Planets[i], system.World.Bodies[i + 1]);
                Assert.Equal(SolarSystemData.Planets[i].Name, system.Planets[i].Name);
                Assert.Same(system.Sun, system.Planets[i].Parent);
                Assert.Equal(BodyType.Planet, system.Planets[i].Type);
            }
        }

        [Fact]
        public void EachBodyCarriesItsPublishedPhysicalProperties()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Planet planet in system.Planets)
            {
                PlanetData data = system.GetReferenceData(planet);
                Approx.Relative(data.MassKg, planet.Mass, 1e-12, planet.Name + " mass");
                Approx.Relative(data.MeanRadiusMetres, planet.Radius, 1e-12, planet.Name + " radius");
                Approx.Relative(data.RotationPeriodSeconds, planet.RotationPeriod, 1e-12, planet.Name + " rotation period");
                Approx.Relative(data.AxialTiltDegrees * Math.PI / 180.0, planet.AxialTilt, 1e-12, planet.Name + " axial tilt");
            }

            Approx.Relative(system.SunData.MassKg, system.Sun.Mass, 1e-12, "Sun mass");
            Approx.Relative(system.SunData.LuminosityWatts, system.Sun.Luminosity, 1e-12, "Sun luminosity");
            Assert.True(system.GetPlanet("Venus").RotationAxis.Y < 0.0, "Venus spins upside down (retrograde)");
            Assert.True(system.GetPlanet("Earth").RotationAxis.Y > 0.9, "Earth's axis is mostly along ecliptic north");
        }

        [Fact]
        public void TheSystemStartsWithItsBarycentreAtTheOriginAndAtRest()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var bodies = system.World.Bodies;

            Assert.True(SystemMeasurements.CenterOfMass(bodies).Length < 100.0, "centre of mass within 100 m of the origin");
            Approx.Absolute(0.0, SystemMeasurements.TotalMomentum(bodies).Length / SystemMeasurements.MomentumScale(bodies), 1e-12, "momentum fraction");
        }

        [Fact]
        public void TheSun_RecoilsAtAboutTwelveMetresPerSecond()
        {
            // Mostly Jupiter's pull: a planet of 1/1000 of the Sun's mass at 13 km/s moves the Sun at ~13 m/s.
            SolarSystem system = SolarSystemFactory.Create();

            double speed = system.Sun.Velocity.Length;

            Assert.True(speed > 5.0 && speed < 20.0, "Sun's barycentric speed " + speed.ToString("F2") + " m/s");
        }

        [Fact]
        public void EachPlanetStartsBetweenItsPerihelionAndAphelion_ForwardInItsOrbit()
        {
            SolarSystem system = SolarSystemFactory.Create();
            double previousDistance = 0.0;

            foreach (Planet planet in system.Planets)
            {
                OrbitData orbit = system.GetReferenceData(planet).Orbit;
                double distance = planet.DistanceTo(system.Sun);

                Assert.True(distance >= orbit.PerihelionMetres * 0.9999 && distance <= orbit.AphelionMetres * 1.0001,
                    planet.Name + " distance " + (distance / AU).ToString("F4") + " AU");
                Assert.True(distance > previousDistance, planet.Name + " starts farther out than the previous planet");
                previousDistance = distance;
            }
        }

        [Fact]
        public void Earth_StartsWhereEarthReallyWasAtJ2000()
        {
            // On 2000-01-01 12:00 the Earth was 0.9833 AU from the Sun at heliocentric ecliptic
            // longitude of about 100.4 degrees (the Sun appeared at 280.4 degrees from Earth).
            // Planets only: with the Moon added, Earth itself sits up to 4,700 km off the published
            // Earth-Moon barycentre position (and out of the ecliptic plane), which is tested separately.
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);
            Vector3d fromSun = system.GetPlanet("Earth").Position - system.Sun.Position;

            double longitudeDegrees = EclipticFrame.EclipticLongitude(fromSun) * 180.0 / Math.PI;

            Approx.Relative(0.98333, fromSun.Length / AU, 3e-4, "Earth-Sun distance (AU)");
            Approx.Absolute(100.38, longitudeDegrees, 0.15, "heliocentric longitude (degrees)");
            Assert.True(Math.Abs(fromSun.Y) < 1e5, "Earth is in the ecliptic plane (within 100 km)");
        }

        [Fact]
        public void Jupiter_StartsAtItsJ2000Position()
        {
            // At J2000 Jupiter's heliocentric longitude was about 36.3 degrees at 4.97 AU.
            SolarSystem system = SolarSystemFactory.Create();
            Vector3d fromSun = system.GetPlanet("Jupiter").Position - system.Sun.Position;

            double longitudeDegrees = EclipticFrame.EclipticLongitude(fromSun) * 180.0 / Math.PI;

            Approx.Absolute(36.3, longitudeDegrees, 0.3, "heliocentric longitude (degrees)");
            Approx.Absolute(4.97, fromSun.Length / AU, 0.02, "distance (AU)");
        }

        [Fact]
        public void WithoutCompensation_TheFactoryReproducesThePublishedElementsExactly()
        {
            // With the Sun-only central mass, the starting state must convert straight back to the
            // tabulated elements: a proof the elements-to-state step (and the data) are consistent.
            SolarSystem system = SolarSystemFactory.Create(compensateForInnerPlanets: false, includeMoons: false);

            foreach (Planet planet in system.Planets)
            {
                KeplerElements published = system.GetReferenceData(planet).Orbit.ToKeplerElements();
                OrbitalElements actual = OrbitalMechanics.ComputeElements(planet, system.Sun);

                Approx.Relative(published.SemiMajorAxis, actual.SemiMajorAxis, 1e-9, planet.Name + " a");
                Approx.Absolute(published.Eccentricity, actual.Eccentricity, 1e-9, planet.Name + " e");
                Approx.Absolute(Math.Abs(published.Inclination), actual.Inclination, 1e-8, planet.Name + " i");
                if (planet.Name != "Earth") // Earth's tabulated inclination is ~0 and slightly negative: its node is not meaningful
                {
                    Approx.Absolute(0.0, AngleBetween(published.LongitudeOfAscendingNode, actual.LongitudeOfAscendingNode), 1e-8, planet.Name + " node");
                    Approx.Absolute(0.0, AngleBetween(published.ArgumentOfPeriapsis, actual.ArgumentOfPeriapsis), 1e-7, planet.Name + " argument of periapsis");
                }
            }
        }

        [Fact]
        public void WithCompensation_StartingOrbitsStayCloseToThePublishedOnes()
        {
            // The default places each planet around the barycentre of everything inside its orbit. Seen from
            // the Sun alone, an outer planet then differs slightly: the Sun moves ~12 m/s around that
            // barycentre (0.13% of Saturn's speed) and sits up to 7e8 m off-centre (0.05% of Saturn's
            // distance). So the Sun-only elements shift by a few tenths of a percent, no more.
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Planet planet in system.Planets)
            {
                KeplerElements published = system.GetReferenceData(planet).Orbit.ToKeplerElements();
                OrbitalElements actual = OrbitalMechanics.ComputeElements(planet, system.Sun);

                Approx.Relative(published.SemiMajorAxis, actual.SemiMajorAxis, 6e-3, planet.Name + " a");
                Approx.Absolute(published.Eccentricity, actual.Eccentricity, 6e-3, planet.Name + " e");
                Approx.Absolute(Math.Abs(published.Inclination), actual.Inclination, 1e-3 * Math.PI / 180.0 + 1e-4, planet.Name + " i");
            }
        }

        [Fact]
        public void GetPlanet_IsCaseInsensitive_AndRejectsUnknownNames()
        {
            SolarSystem system = SolarSystemFactory.Create();

            Assert.Same(system.Planets[2], system.GetPlanet("earth"));
            Assert.Same(system.Planets[4], system.GetPlanet("JUPITER"));
            Assert.Throws<ArgumentException>(() => { system.GetPlanet("Pluto"); });
            Assert.Throws<ArgumentNullException>(() => { system.GetPlanet(null); });
            Assert.Throws<ArgumentNullException>(() => { system.GetReferenceData(null); });
        }

        [Fact]
        public void SimulatedDate_StartsAtJ2000_AndFollowsTheClock()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Assert.Equal(new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc), system.CurrentDate);

            system.World.Advance(10.0 * 86400.0);

            Assert.Equal(new DateTime(2000, 1, 11, 12, 0, 0, DateTimeKind.Utc), system.CurrentDate);
        }

        [Fact]
        public void Reset_ReturnsEveryBodyToJ2000_AndReplaysIdentically()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Vector3d earthStart = system.GetPlanet("Earth").Position;

            system.World.Advance(30.0 * 86400.0);
            Vector3d firstRun = system.GetPlanet("Earth").Position;
            system.World.ResetToInitialState();

            Assert.Equal(earthStart, system.GetPlanet("Earth").Position);
            Assert.Equal(system.SunData.Name, system.Sun.Name);
            system.World.Advance(30.0 * 86400.0);
            Assert.Equal(firstRun, system.GetPlanet("Earth").Position);
        }

        [Fact]
        public void Create_RejectsAnInvalidTimeStep()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { SolarSystemFactory.Create(0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { SolarSystemFactory.Create(-5.0); });
        }

        private static double AngleBetween(double a, double b)
        {
            double d = (a - b) % (2.0 * Math.PI);
            if (d > Math.PI) d -= 2.0 * Math.PI;
            if (d < -Math.PI) d += 2.0 * Math.PI;
            return Math.Abs(d);
        }
    }
}
