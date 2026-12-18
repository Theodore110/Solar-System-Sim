using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.CelestialBodies
{
    /// <summary>Initial conditions of the moons (no time stepping needed for most of these).</summary>
    public class MoonFactoryTests
    {
        private const double RadiansToDegrees = 180.0 / Math.PI;

        private static double AngleDegrees(Vector3d a, Vector3d b)
        {
            double c = Vector3d.Dot(a.Normalized(), b.Normalized());
            return Math.Acos(Math.Max(-1.0, Math.Min(1.0, c))) * RadiansToDegrees;
        }

        [Fact]
        public void Create_AddsTheSunEightPlanetsAndEighteenMoons_PlanetsKeepTheirIndices()
        {
            SolarSystem system = SolarSystemFactory.Create();

            Assert.Equal(1 + 8 + SolarSystemData.Moons.Count, system.World.Bodies.Count);
            Assert.Equal(18, system.Moons.Count);
            Assert.Same(system.Sun, system.World.Bodies[0]);
            for (int i = 0; i < 8; i++) Assert.Same(system.Planets[i], system.World.Bodies[i + 1]);
            for (int i = 0; i < system.Moons.Count; i++) Assert.Same(system.Moons[i], system.World.Bodies[9 + i]);
        }

        [Fact]
        public void EachMoonKnowsItsPlanet_AndEachPlanetListsItsMoons()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                MoonData data = system.GetMoonData(moon);
                Assert.Equal(BodyType.Moon, moon.Type);
                Assert.Same(system.GetPlanet(data.ParentName), moon.Parent);
                Assert.Same(moon.Parent, moon.ParentPlanet);
                Assert.Same(moon, system.GetMoon(moon.Name.ToLowerInvariant()));
                Approx.Relative(data.MassKg, moon.Mass, 1e-12, moon.Name + " mass");
                Approx.Relative(data.MeanRadiusMetres, moon.Radius, 1e-12, moon.Name + " radius");
            }

            Assert.Equal(1, system.GetPlanet("Earth").MoonCount);
            Assert.Equal(2, system.GetPlanet("Mars").MoonCount);
            Assert.Equal(4, system.GetPlanet("Jupiter").MoonCount);
            Assert.Equal(5, system.GetPlanet("Saturn").MoonCount);
            Assert.Equal(5, system.GetPlanet("Uranus").MoonCount);
            Assert.Equal(1, system.GetPlanet("Neptune").MoonCount);
            Assert.Equal(0, system.GetPlanet("Mercury").MoonCount);
            Assert.Equal(0, system.GetPlanet("Venus").MoonCount);
        }

        [Fact]
        public void WithoutMoons_TheSystemIsTheStage4One()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);

            Assert.Equal(0, system.Moons.Count);
            Assert.Equal(9, system.World.Bodies.Count);
            Assert.Equal(0, system.GetPlanet("Jupiter").MoonCount);
            Assert.Throws<ArgumentException>(() => { system.GetMoon("Moon"); });
        }

        [Fact]
        public void GetMoon_RejectsUnknownAndNullNames()
        {
            SolarSystem system = SolarSystemFactory.Create();

            Assert.Throws<ArgumentException>(() => { system.GetMoon("Charon"); });
            Assert.Throws<ArgumentNullException>(() => { system.GetMoon(null); });
            Assert.Throws<ArgumentNullException>(() => { system.GetMoonData(null); });
        }

        [Fact]
        public void EachMoonStartsBetweenItsPericentreAndApocentre_AroundItsPlanet()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                MoonOrbitData orbit = system.GetMoonData(moon).Orbit;
                double distance = moon.DistanceTo(moon.Parent);
                double a = orbit.SemiMajorAxisMetres;

                // The moon is placed around the barycentre of its planet's system, not the planet's centre, so allow 3%
                // (the Earth sits 1.2% of the Moon's distance off the Earth-Moon barycentre; for the others it is far less).
                Assert.True(distance >= a * (1.0 - orbit.Eccentricity) * 0.97 && distance <= a * (1.0 + orbit.Eccentricity) * 1.03,
                    moon.Name + " starts " + (distance / 1000.0).ToString("F0") + " km from " + moon.Parent.Name);
            }
        }

        [Fact]
        public void EachMoonOrbitIsTiltedFromItsReferencePlaneByThePublishedInclination()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                MoonData data = system.GetMoonData(moon);
                Vector3d referenceNormal = data.Plane == ReferencePlane.Ecliptic ? Vector3d.UnitY : moon.Parent.RotationAxis;
                OrbitalElements elements = OrbitalMechanics.ComputeElements(moon, moon.Parent);

                double angle = AngleDegrees(elements.SpecificAngularMomentum, referenceNormal);

                Approx.Absolute(data.Orbit.InclinationDegrees, angle, 0.1, moon.Name + " inclination to its reference plane (degrees)");
            }
        }

        [Fact]
        public void TheMoon_OrbitsProgradeAndTriton_Retrograde()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                Vector3d h = OrbitalMechanics.ComputeElements(moon, moon.Parent).SpecificAngularMomentum;
                double alongPlanetSpin = Vector3d.Dot(h.Normalized(), moon.Parent.RotationAxis);

                if (moon.Name == "Triton") Assert.True(alongPlanetSpin < -0.9, "Triton moves against Neptune's spin");
                else if (moon.Name != "Iapetus") Assert.True(alongPlanetSpin > 0.9, moon.Name + " moves with its planet's spin");
            }
        }

        [Fact]
        public void EarthMoonBarycentre_StartsExactlyWherePlanetsOnlyEarthWas()
        {
            // The published orbit of "Earth" is that of the Earth-Moon barycentre. Everything is compared relative to the
            // Sun because adding moons also shifts the system barycentre (a rigid shift of all bodies).
            SolarSystem planetsOnly = SolarSystemFactory.Create(includeMoons: false);
            SolarSystem full = SolarSystemFactory.Create();
            var earthMoon = new List<CelestialBody> { full.GetPlanet("Earth"), full.GetMoon("Moon") };

            Vector3d expectedPosition = planetsOnly.GetPlanet("Earth").Position - planetsOnly.Sun.Position;
            Vector3d expectedVelocity = planetsOnly.GetPlanet("Earth").Velocity - planetsOnly.Sun.Velocity;
            Vector3d position = SystemMeasurements.CenterOfMass(earthMoon) - full.Sun.Position;
            Vector3d velocity = SystemMeasurements.CenterOfMassVelocity(earthMoon) - full.Sun.Velocity;

            Approx.Absolute(0.0, (position - expectedPosition).Length, 1.0, "barycentre position error (m)");
            Approx.Absolute(0.0, (velocity - expectedVelocity).Length, 1e-6, "barycentre velocity error (m/s)");
        }

        [Fact]
        public void TheEarth_StartsAboutFourThousandSevenHundredKilometresFromTheEarthMoonBarycentre()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var earthMoon = new List<CelestialBody> { system.GetPlanet("Earth"), system.GetMoon("Moon") };

            double offset = (system.GetPlanet("Earth").Position - SystemMeasurements.CenterOfMass(earthMoon)).Length;

            Assert.True(offset > 4.3e6 && offset < 5.0e6, "Earth-barycentre distance " + offset.ToString("E3") + " m");
            Approx.Relative(system.GetMoon("Moon").Mass / (system.GetPlanet("Earth").Mass + system.GetMoon("Moon").Mass),
                offset / system.GetMoon("Moon").DistanceTo(system.GetPlanet("Earth")), 1e-9, "mass ratio equals distance ratio");
        }

        [Fact]
        public void TheWholeSystemStartsWithItsBarycentreAtTheOriginAndAtRest()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var bodies = system.World.Bodies;

            Assert.True(SystemMeasurements.CenterOfMass(bodies).Length < 100.0, "centre of mass within 100 m of the origin");
            Approx.Absolute(0.0, SystemMeasurements.TotalMomentum(bodies).Length / SystemMeasurements.MomentumScale(bodies), 1e-12, "momentum fraction");
        }

        [Fact]
        public void EachPlanetWithMoons_KeepsItsPlanetsOnlyBarycentricOrbit()
        {
            // Every planet+moons system's common centre of mass must start on the planet's published orbit,
            // so adding moons changes the planets' paths round the Sun by nothing but the moons' own wobble.
            SolarSystem planetsOnly = SolarSystemFactory.Create(includeMoons: false);
            SolarSystem full = SolarSystemFactory.Create();

            foreach (Planet planet in full.Planets)
            {
                var subsystem = new List<CelestialBody> { planet };
                foreach (Moon moon in planet.Moons) subsystem.Add(moon);

                Vector3d position = SystemMeasurements.CenterOfMass(subsystem) - full.Sun.Position;
                Vector3d expected = planetsOnly.GetPlanet(planet.Name).Position - planetsOnly.Sun.Position;

                Approx.Absolute(0.0, (position - expected).Length, 10.0, planet.Name + " system position error (m)");
            }
        }

        [Fact]
        public void MoonsAreTidallyLocked_TheirDayEqualsTheirOrbitalPeriod()
        {
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                MoonData data = system.GetMoonData(moon);
                Approx.Relative(data.SiderealOrbitalPeriodSeconds, moon.RotationPeriod, 1e-12, moon.Name + " rotation period");
            }

            Vector3d moonAxis = system.GetMoon("Moon").RotationAxis;
            Approx.Absolute(0.0, (moonAxis - Vector3d.UnitY).Length, 1e-12, "the Moon's spin axis is ecliptic north");
        }

        [Fact]
        public void EveryMoonSpinsTheSameWayItOrbits_SoItKeepsOneFaceTowardItsPlanet()
        {
            // The spin axis only has a tilt (no azimuth), so it is an approximation of the orbit normal: for Triton
            // (inclination 157 degrees to Neptune's equator) the angle between them is 23 degrees, for the rest at most 15.
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                Vector3d orbitNormal = OrbitalMechanics.ComputeElements(moon, moon.Parent).SpecificAngularMomentum.Normalized();
                double alignment = Vector3d.Dot(orbitNormal, moon.RotationAxis);

                Assert.True(alignment > 0.9, moon.Name + ": spin axis and orbit normal agree to only " + alignment.ToString("F3"));
            }
        }

        [Fact]
        public void DefaultTimeStep_ResolvesPhobosAboutFiveHundredTimesPerOrbit()
        {
            SolarSystem system = SolarSystemFactory.Create();
            double phobosPeriod = system.GetMoonData(system.GetMoon("Phobos")).SiderealOrbitalPeriodSeconds;

            Assert.Equal(SolarSystemFactory.RecommendedMaxTimeStep(true), system.World.MaxTimeStep);
            Approx.Relative(phobosPeriod / SolarSystemFactory.RecommendedStepsPerOrbit, system.World.MaxTimeStep, 1e-9, "default step");
            Assert.True(system.World.MaxTimeStep > 50.0 && system.World.MaxTimeStep < 60.0, "step " + system.World.MaxTimeStep);
            Assert.Equal(3600.0, SolarSystemFactory.RecommendedMaxTimeStep(false));
            Assert.Equal(3600.0, SolarSystemFactory.Create(includeMoons: false).World.MaxTimeStep);
        }

        [Fact]
        public void TooLongATimeStepForTheFastestMoon_IsRejectedWithAHelpfulMessage()
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() => { SolarSystemFactory.Create(maxTimeStep: 3600.0); });
            Assert.True(ex.Message.Contains("moon"), ex.Message);

            SolarSystemFactory.Create(maxTimeStep: 250.0);                       // under the limit of about 275 s
            SolarSystemFactory.Create(maxTimeStep: 3600.0, includeMoons: false); // planets alone need no such limit
        }
    }
}
