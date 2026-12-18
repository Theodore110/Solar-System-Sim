using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class DetailPolicyTests
    {
        [Fact]
        public void PlanetsAndTheSun_AlwaysShowDetail_MoonsOnlyWhenTheCameraIsNear()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var scale = new VisualizationScale();
            var policy = new DetailPolicy(system, scale, new IsolationFilter());
            Planet earth = system.GetPlanet("Earth");
            Moon moon = system.GetMoon("Moon");
            Vector3d farAway = new Vector3d(500.0, 100.0, 500.0);
            Vector3d nearEarth = scale.RenderPosition(earth) + new Vector3d(0.3, 0.1, 0.0);

            Assert.True(policy.IsDetailVisible(system.Sun, farAway));
            Assert.True(policy.IsDetailVisible(earth, farAway));
            Assert.False(policy.IsDetailVisible(moon, farAway));
            Assert.True(policy.IsDetailVisible(moon, nearEarth));
            Assert.Throws<ArgumentNullException>(() => { policy.IsDetailVisible(null, nearEarth); });
        }

        [Fact]
        public void IsolatingAPlanet_KeepsItsMoonDetailAtAnyDistance_ButNotOtherPlanetsMoons()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var isolation = new IsolationFilter();
            var policy = new DetailPolicy(system, new VisualizationScale(), isolation);
            Vector3d farAway = new Vector3d(-500.0, 100.0, 500.0);

            Assert.False(policy.IsDetailVisible(system.GetMoon("Io"), farAway));

            isolation.Isolate(system.GetPlanet("Jupiter"));
            Assert.True(policy.IsDetailVisible(system.GetMoon("Io"), farAway));
            Assert.False(policy.IsDetailVisible(system.GetMoon("Titan"), farAway));

            isolation.Clear();
            Assert.False(policy.IsDetailVisible(system.GetMoon("Io"), farAway));
        }

        [Fact]
        public void EveryBodyName_CanBeDrawnWithTheBuiltInFont()
        {
            SolarSystem system = SolarSystemFactory.Create();
            foreach (CelestialBody body in system.World.Bodies)
            {
                foreach (char c in body.Name) Assert.True(BitmapFont.HasGlyph(c), body.Name + " contains '" + c + "' which the font cannot draw");
                foreach (char c in body.Name.ToUpperInvariant()) Assert.True(BitmapFont.HasGlyph(c), body.Name + " (upper case) contains '" + c + "'");
            }
        }

        [Fact]
        public void TheGravityArrow_PointsFromTheBodyTowardsItsParent_AsDrawn()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();
            system.World.Advance(3600.0);

            foreach (CelestialBody body in new CelestialBody[] { system.GetPlanet("Earth"), system.GetPlanet("Neptune"), system.GetMoon("Moon"), system.GetMoon("Io"), system.GetMoon("Triton"), system.GetMoon("Phobos") })
            {
                Vector3d arrow = scale.RenderGravityDirection(body);
                Vector3d towardsParent = (scale.RenderAnchor(body) - scale.RenderPosition(body)).Normalized();

                Approx.Absolute(1.0, arrow.Length, 1e-9, body.Name + " arrow length");
                double cosine = Vector3d.Dot(arrow, towardsParent);
                Assert.True(cosine > 0.9999, body.Name + ": the gravity arrow and the drawn direction to the parent agree only to cos = " + cosine.ToString("F6"));
            }

            Assert.Equal(Vector3d.Zero, scale.RenderGravityDirection(system.Sun));
            Assert.Equal(Vector3d.Zero, scale.RenderDirection(system.GetPlanet("Earth"), Vector3d.Zero));
        }

        [Fact]
        public void ANeptuneLikeSystem_HasATotalAccelerationThatDoesNotPointAtTheSun_WhichIsWhyTheArrowShowsTheParentsPull()
        {
            // Documents the physical reason for the choice above: Triton pulls Neptune harder than the Sun does.
            SolarSystem system = SolarSystemFactory.Create();
            Planet neptune = system.GetPlanet("Neptune");
            Moon triton = system.GetMoon("Triton");
            double tritonPull = PhysicsConstants.GravitationalConstant * triton.Mass / (triton.Position - neptune.Position).LengthSquared;
            double sunPull = PhysicsConstants.GravitationalConstant * system.Sun.Mass / (system.Sun.Position - neptune.Position).LengthSquared;

            Assert.True(tritonPull > sunPull, "Triton " + tritonPull.ToString("E2") + " vs Sun " + sunPull.ToString("E2"));
        }
    }
}
