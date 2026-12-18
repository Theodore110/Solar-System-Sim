using System;
using System.Collections.Generic;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Data
{
    /// <summary>
    /// Sanity checks on the moon reference data. As for the planets, values are compared with well-known numbers
    /// and with each other (Kepler's third law links a moon's distance to its period), which catches typing errors.
    /// </summary>
    public class MoonDataTests
    {
        private static MoonData Moon(string name)
        {
            foreach (MoonData moon in SolarSystemData.Moons)
            {
                if (moon.Name == name) return moon;
            }

            throw new ArgumentException(name);
        }

        [Fact]
        public void TheRequiredMoonsAreAllPresent_WithTheRightParents()
        {
            string[][] expected =
            {
                new[] { "Earth", "Moon" },
                new[] { "Mars", "Phobos", "Deimos" },
                new[] { "Jupiter", "Io", "Europa", "Ganymede", "Callisto" },
                new[] { "Saturn", "Titan", "Enceladus", "Rhea", "Iapetus", "Dione" },
                new[] { "Uranus", "Titania", "Oberon", "Ariel", "Umbriel", "Miranda" },
                new[] { "Neptune", "Triton" },
            };

            int total = 0;
            foreach (string[] group in expected)
            {
                string planet = group[0];
                for (int i = 1; i < group.Length; i++)
                {
                    Assert.Equal(planet, Moon(group[i]).ParentName);
                    total++;
                }

                Assert.Equal(group.Length - 1, SolarSystemData.MoonsOf(planet).Count);
            }

            Assert.Equal(total, SolarSystemData.Moons.Count);
            Assert.Equal(0, SolarSystemData.MoonsOf("Mercury").Count);
            Assert.Equal(0, SolarSystemData.MoonsOf("Venus").Count);
        }

        [Fact]
        public void MoonsOf_ListsTheNearestMoonFirst_AndIgnoresCase()
        {
            IReadOnlyList<MoonData> saturn = SolarSystemData.MoonsOf("SATURN");

            Assert.Equal("Enceladus", saturn[0].Name);
            Assert.Equal("Iapetus", saturn[saturn.Count - 1].Name);
            for (int i = 1; i < saturn.Count; i++)
            {
                Assert.True(saturn[i].Orbit.SemiMajorAxisKm > saturn[i - 1].Orbit.SemiMajorAxisKm, "sorted by distance");
            }

            Assert.Throws<ArgumentNullException>(() => { SolarSystemData.MoonsOf(null); });
        }

        [Fact]
        public void EveryValueIsPhysicallyValid()
        {
            var names = new HashSet<string>();
            foreach (MoonData m in SolarSystemData.Moons)
            {
                Assert.True(names.Add(m.Name), m.Name + " appears twice");
                Assert.True(m.MassKg > 0.0 && m.MeanRadiusMetres > 0.0, m.Name + ": mass and radius positive");
                Assert.True(m.SiderealOrbitalPeriodDays > 0.0, m.Name + ": period positive");
                Assert.True(m.Orbit.SemiMajorAxisKm > 0.0, m.Name + ": semi-major axis positive");
                Assert.True(m.Eccentricity >= 0.0 && m.Eccentricity < 1.0, m.Name + ": bound orbit");
                Assert.True(m.Orbit.InclinationDegrees >= 0.0 && m.Orbit.InclinationDegrees <= 180.0, m.Name + ": inclination in 0..180");
            }
        }

        [Fact]
        public void MassesFollowFromTheTabulatedGM_AndMatchKnownValues()
        {
            Approx.Relative(7.342e22, Moon("Moon").MassKg, 1.5e-3, "Moon");
            Approx.Relative(8.93e22, Moon("Io").MassKg, 1.5e-3, "Io");
            Approx.Relative(1.482e23, Moon("Ganymede").MassKg, 1.5e-3, "Ganymede");
            Approx.Relative(1.345e23, Moon("Titan").MassKg, 1.5e-3, "Titan");
            Approx.Relative(2.14e22, Moon("Triton").MassKg, 3e-3, "Triton");
            Approx.Relative(1.07e16, Moon("Phobos").MassKg, 1.5e-2, "Phobos");
        }

        [Fact]
        public void Sizes_MatchWellKnownValues_AndGanymedeIsTheLargestMoon()
        {
            Approx.Relative(1.7374e6, Moon("Moon").MeanRadiusMetres, 1e-3, "Moon radius");
            Approx.Relative(2.5748e6, Moon("Titan").MeanRadiusMetres, 1e-3, "Titan radius");
            Approx.Relative(1.3526e6, Moon("Triton").MeanRadiusMetres, 1e-3, "Triton radius");

            foreach (MoonData m in SolarSystemData.Moons)
            {
                Assert.True(Moon("Ganymede").MeanRadiusMetres >= m.MeanRadiusMetres, "Ganymede is at least as large as " + m.Name);
            }

            // Ganymede and Titan are bigger than the planet Mercury (radius 2,439.4 km).
            Assert.True(Moon("Ganymede").MeanRadiusMetres > 2.4394e6 && Moon("Titan").MeanRadiusMetres > 2.4394e6, "bigger than Mercury");
        }

        [Fact]
        public void KeplersThirdLaw_LinksEachMoonsDistanceToItsPublishedPeriod()
        {
            // The period computed from a and the parent's total mass (planet + all its moons) must match the separately
            // published sidereal period. The tolerance (0.3%) allows for what the point-mass model leaves out (planetary
            // oblateness, solar pull on the Moon) and still catches any mistyped distance, GM or period.
            foreach (PlanetData planet in SolarSystemData.Planets)
            {
                IReadOnlyList<MoonData> moons = SolarSystemData.MoonsOf(planet.Name);
                double systemMass = planet.MassKg;
                foreach (MoonData m in moons) systemMass += m.MassKg;

                foreach (MoonData m in moons)
                {
                    double mu = PhysicsConstants.GravitationalConstant * systemMass;
                    double keplerPeriodDays = OrbitalMechanics.Period(mu, m.Orbit.SemiMajorAxisMetres) / PhysicsConstants.SecondsPerDay;

                    Approx.Relative(m.SiderealOrbitalPeriodDays, keplerPeriodDays, 3e-3, m.Name + " period from Kepler's third law");
                }
            }
        }

        [Fact]
        public void OnlyTritonIsRetrograde_AndItsPhaseIsFlaggedAsChosen()
        {
            foreach (MoonData m in SolarSystemData.Moons)
            {
                Assert.Equal(m.Name == "Triton", m.IsRetrograde);
            }

            foreach (string name in new[] { "Miranda", "Ariel", "Umbriel", "Titania", "Oberon", "Triton" })
            {
                Assert.False(Moon(name).AreInitialPhasesPublished, name + " has no published starting phase");
            }

            foreach (string name in new[] { "Moon", "Phobos", "Deimos", "Io", "Europa", "Ganymede", "Callisto", "Titan", "Enceladus", "Rhea", "Iapetus", "Dione" })
            {
                Assert.True(Moon(name).AreInitialPhasesPublished, name + " has a published starting phase");
            }
        }

        [Fact]
        public void OnlyTheMoonUsesTheEcliptic_AllOthersUseTheirPlanetsEquator()
        {
            foreach (MoonData m in SolarSystemData.Moons)
            {
                Assert.Equal(m.Name == "Moon" ? ReferencePlane.Ecliptic : ReferencePlane.PlanetEquator, m.Plane);
            }
        }

        [Fact]
        public void TheGalileanMoonsStartInTheLaplaceResonance()
        {
            // Io, Europa and Ganymede are locked in a 1:2:4 resonance in which the mean longitudes obey
            // L(Io) - 3 L(Europa) + 2 L(Ganymede) = 180 degrees. The published starting angles must satisfy it,
            // which checks three moons' worth of typed-in angles at once. (Mean longitude = node + argument + anomaly.)
            double Longitude(string name)
            {
                MoonOrbitData o = Moon(name).Orbit;
                return o.LongitudeOfAscendingNodeDegrees + o.ArgumentOfPeriapsisDegrees + o.MeanAnomalyDegrees;
            }

            double combination = Longitude("Io") - 3.0 * Longitude("Europa") + 2.0 * Longitude("Ganymede");
            double wrapped = ((combination % 360.0) + 360.0) % 360.0;

            Approx.Absolute(180.0, wrapped, 0.1, "resonance angle (degrees)");
        }

        [Fact]
        public void ToKeplerElements_ConvertsUnitsToMetresAndRadians()
        {
            KeplerElements titan = Moon("Titan").Orbit.ToKeplerElements();

            Approx.Relative(1.2219e9, titan.SemiMajorAxis, 1e-12, "semi-major axis in metres");
            Approx.Absolute(0.3 * Math.PI / 180.0, titan.Inclination, 1e-12, "inclination in radians");
            Approx.Absolute(11.7 * Math.PI / 180.0, titan.MeanAnomaly, 1e-12, "mean anomaly in radians");
        }
    }
}
