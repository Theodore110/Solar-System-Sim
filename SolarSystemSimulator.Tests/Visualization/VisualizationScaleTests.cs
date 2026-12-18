using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    /// <summary>The documented display scale: it may bend sizes and moon distances, but never order, direction or shape.</summary>
    public class VisualizationScaleTests
    {
        private const double AU = PhysicsConstants.AstronomicalUnit;

        [Fact]
        public void HeliocentricPositions_AreLinear_TenUnitsPerAU()
        {
            var scale = new VisualizationScale();

            Vector3d earth = scale.ToRenderPosition(new Vector3d(AU, 0.0, 0.0));
            Vector3d mixed = scale.ToRenderPosition(new Vector3d(0.5 * AU, -2.0 * AU, 3.0 * AU));

            Approx.Absolute(10.0, earth.X, 1e-9, "1 AU in render units");
            Approx.Absolute(0.0, (mixed - new Vector3d(5.0, -20.0, 30.0)).Length, 1e-9, "linear in every axis");
            Approx.Absolute(20.0, scale.ToRenderLength(2.0 * AU), 1e-9, "length conversion");
            Assert.Equal(Vector3d.Zero, scale.ToRenderPosition(Vector3d.Zero));
        }

        [Fact]
        public void BodyRadii_FollowTheSquareRootRule_AndKeepTheirOrder()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            Approx.Absolute(0.12, scale.RenderRadius(VisualizationScale.EarthRadiusMetres), 1e-12, "Earth");
            Approx.Relative(0.12 * Math.Sqrt(system.Sun.Radius / VisualizationScale.EarthRadiusMetres), scale.RenderRadius(system.Sun), 1e-12, "Sun");
            Assert.True(scale.RenderRadius(system.Sun) > 1.1 && scale.RenderRadius(system.Sun) < 1.4, "Sun about 1.25 units");

            // The order of drawn sizes equals the order of true sizes for every pair of bodies.
            var all = new List<CelestialBody>(system.World.Bodies);
            for (int i = 0; i < all.Count; i++)
            {
                for (int j = 0; j < all.Count; j++)
                {
                    if (all[i].Radius > all[j].Radius)
                        Assert.True(scale.RenderRadius(all[i]) >= scale.RenderRadius(all[j]), all[i].Name + " is not drawn smaller than " + all[j].Name);
                }
            }

            Assert.True(scale.RenderRadius(system.GetPlanet("Jupiter")) > scale.RenderRadius(system.GetPlanet("Saturn")), "Jupiter bigger than Saturn");
            Assert.True(scale.RenderRadius(system.GetPlanet("Earth")) > scale.RenderRadius(system.GetPlanet("Mars")), "Earth bigger than Mars");
        }

        [Fact]
        public void TinyMoons_AreNeverDrawnSmallerThanTheMinimumRadius()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            foreach (CelestialBody body in system.World.Bodies)
            {
                Assert.True(scale.RenderRadius(body) >= scale.MinimumRenderRadius, body.Name);
            }

            Approx.Absolute(scale.MinimumRenderRadius, scale.RenderRadius(system.GetMoon("Deimos")), 1e-12, "Deimos is raised to the minimum");
        }

        [Fact]
        public void EverySphereStartsClearOfEveryOtherSphere_PlanetsAndTheSun()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);
            var bodies = system.World.Bodies;

            for (int i = 0; i < bodies.Count; i++)
            {
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    double separation = (scale.RenderPosition(bodies[i]) - scale.RenderPosition(bodies[j])).Length;
                    double touching = scale.RenderRadius(bodies[i]) + scale.RenderRadius(bodies[j]);
                    Assert.True(separation > 1.5 * touching, bodies[i].Name + " and " + bodies[j].Name + " are drawn too close");
                }
            }
        }

        [Fact]
        public void Mercury_StaysOutsideTheSunAtPerihelion()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);
            double perihelion = scale.ToRenderLength(system.GetReferenceData(system.GetPlanet("Mercury")).Orbit.PerihelionMetres);

            Assert.True(perihelion > scale.RenderRadius(system.Sun) + scale.RenderRadius(system.GetPlanet("Mercury")) + 1.0,
                "Mercury at perihelion is " + perihelion.ToString("F2") + " units from the Sun's centre");
        }

        [Fact]
        public void PlanetsKeepTheirTrueOrderAndDistanceRatios()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);

            double previous = 0.0;
            foreach (Planet planet in system.Planets)
            {
                Vector3d render = scale.RenderPosition(planet);
                double distance = (render - scale.RenderPosition(system.Sun)).Length;
                Assert.True(distance > previous, planet.Name);
                previous = distance;

                Approx.Relative(planet.DistanceTo(system.Sun) / AU * 10.0, distance, 1e-9, planet.Name + " render distance");
            }

            Assert.True(previous > 290.0 && previous < 320.0, "Neptune is about 300 units out, not " + previous);
        }

        [Fact]
        public void Moons_KeepTheirTrueDirectionFromThePlanet_AndOnlyTheDistanceIsRemapped()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Moon moon in system.Moons)
            {
                Vector3d physical = (moon.Position - moon.Parent.Position).Normalized();
                Vector3d drawn = (scale.RenderPosition(moon) - scale.RenderPosition(moon.Parent)).Normalized();

                Approx.Absolute(0.0, (physical - drawn).Length, 1e-9, moon.Name + " direction");
            }
        }

        [Fact]
        public void EveryMoonIsDrawnOutsideItsPlanet_AndMoonsOfOnePlanetAreDrawnInTheirTrueOrderWithoutOverlap()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Planet planet in system.Planets)
            {
                var moons = new List<Moon>(planet.Moons);
                moons.Sort((a, b) => a.DistanceTo(planet).CompareTo(b.DistanceTo(planet)));
                double previousDistance = 0.0;
                double previousRadius = scale.RenderRadius(planet);

                foreach (Moon moon in moons)
                {
                    double distance = (scale.RenderPosition(moon) - scale.RenderPosition(planet)).Length;
                    double radius = scale.RenderRadius(moon);

                    Assert.True(distance > previousDistance, moon.Name + " is not farther out than the previous moon");
                    Assert.True(distance - radius > previousDistance + previousRadius, moon.Name + " overlaps the body inside it");
                    previousDistance = distance;
                    previousRadius = radius;
                }
            }
        }

        [Fact]
        public void SaturnsMoons_AreAllDrawnOutsideTheRings()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();
            Planet saturn = system.GetPlanet("Saturn");
            double ringOuter = RingSystemData.Saturn.OuterRadiusKm * 1000.0 / saturn.Radius * scale.RenderRadius(saturn);

            foreach (Moon moon in saturn.Moons)
            {
                double distance = (scale.RenderPosition(moon) - scale.RenderPosition(saturn)).Length;
                Assert.True(distance - scale.RenderRadius(moon) > ringOuter, moon.Name + " would be drawn inside the rings");
            }
        }

        [Fact]
        public void MoonRenderDistance_GrowsWithTrueDistance_AndStartsOutsideThePlanet()
        {
            var scale = new VisualizationScale();
            double planetRadius = 6.371e6;

            double previous = scale.RenderRadius(planetRadius);
            foreach (double distance in new[] { 0.0, 1e7, 5e7, 2e8, 4e8, 1e9 })
            {
                double drawn = scale.MoonRenderDistance(planetRadius, distance);
                Assert.True(drawn >= scale.RenderRadius(planetRadius) * scale.MoonInnerGap - 1e-12, "outside the planet");
                Assert.True(drawn >= previous, "monotonic");
                previous = drawn;
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => { scale.MoonRenderDistance(0.0, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { scale.MoonRenderDistance(1.0, -1.0); });
        }

        [Fact]
        public void TheScaleDoesNotChangeThePhysics_BodiesAreNotModified()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();
            Vector3d before = system.GetMoon("Titan").Position;
            double radiusBefore = system.GetMoon("Titan").Radius;

            scale.RenderPosition(system.GetMoon("Titan"));
            scale.RenderRadius(system.GetMoon("Titan"));

            Assert.Equal(before, system.GetMoon("Titan").Position);
            Assert.Equal(radiusBefore, system.GetMoon("Titan").Radius);
        }

        [Fact]
        public void Constructor_AndArguments_AreValidated()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(renderUnitsPerAU: 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(earthRenderRadius: -1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(radiusExponent: 1.5); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(minimumRenderRadius: 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(moonInnerGap: 0.5); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(moonSpread: -1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale(moonDistanceExponent: 0.0); });
            Assert.Throws<ArgumentNullException>(() => { new VisualizationScale().RenderPosition(null); });
            Assert.Throws<ArgumentNullException>(() => { new VisualizationScale().RenderRadius((CelestialBody)null); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new VisualizationScale().RenderRadius(0.0); });
        }
    }
}
