using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using Xunit;

namespace SolarSystemSimulator.Tests.Trajectories
{
    public class OrbitPathTests
    {
        private const double G = PhysicsConstants.GravitationalConstant;
        private const double Day = 86400.0;

        private static double DistanceToPolyline(Vector3d point, Vector3d[] path, int count)
        {
            double best = double.MaxValue;
            for (int i = 0; i + 1 < count; i++)
            {
                Vector3d a = path[i];
                Vector3d ab = path[i + 1] - a;
                double t = Math.Max(0.0, Math.Min(1.0, Vector3d.Dot(point - a, ab) / ab.LengthSquared));
                best = Math.Min(best, (point - (a + ab * t)).Length);
            }

            return best;
        }

        [Fact]
        public void TheCurve_StartsAndEndsOnTheBody_AndRunsTheWayItMoves()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.3);
            Vector3d position = world.Bodies[1].Position - world.Bodies[0].Position;
            Vector3d velocity = world.Bodies[1].Velocity - world.Bodies[0].Velocity;
            double mu = G * (TestSystems.SunMass + TestSystems.EarthMass);
            var path = new Vector3d[201];

            int count = OrbitPath.Sample(position, velocity, mu, 200, path);

            Assert.Equal(201, count);
            Approx.Absolute(0.0, (path[0] - position).Length / position.Length, 1e-9, "start point");
            Approx.Absolute(0.0, (path[200] - position).Length / position.Length, 1e-9, "end point");

            // The second point is in the direction of motion.
            Assert.True(Vector3d.Dot(path[1] - path[0], velocity) > 0.0, "the curve is traced in the direction of motion");
        }

        [Fact]
        public void EveryPointOfTheSimulatedOrbit_LiesOnTheCurve_ForAnEccentricOrbit()
        {
            // An independent check: integrate the orbit numerically and measure how far each simulated position is
            // from the polyline built from the starting state alone.
            PhysicsWorld world = TestSystems.SunEarth(0.5, null, 600.0);
            Vector3d position = world.Bodies[1].Position - world.Bodies[0].Position;
            Vector3d velocity = world.Bodies[1].Velocity - world.Bodies[0].Velocity;
            double mu = G * (TestSystems.SunMass + TestSystems.EarthMass);
            double a = 0.5 * (position.Length + 0.0);
            var path = new Vector3d[401];
            int count = OrbitPath.Sample(position, velocity, mu, 400, path);
            double semiMajor = TestSystems.AU; // PlaceAtPeriapsis builds a = 1 AU

            for (int i = 0; i < 24; i++)
            {
                world.Advance(15.0 * Day);
                Vector3d now = world.Bodies[1].Position - world.Bodies[0].Position;

                Assert.True(DistanceToPolyline(now, path, count) < 6e-4 * semiMajor, "step " + i + ": " + (DistanceToPolyline(now, path, count) / semiMajor).ToString("E2") + " of a away from the curve");
            }
        }

        [Fact]
        public void ThePointsFollowKeplersFirstLaw_SumOfDistancesToTheFociIsConstant()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.4);
            Vector3d position = world.Bodies[1].Position - world.Bodies[0].Position;
            Vector3d velocity = world.Bodies[1].Velocity - world.Bodies[0].Velocity;
            double mu = G * (TestSystems.SunMass + TestSystems.EarthMass);
            var path = new Vector3d[121];
            OrbitPath.Sample(position, velocity, mu, 120, path);

            OrbitalElements elements = OrbitalMechanics.ComputeElements(position, velocity, mu);
            Vector3d eccentricityVector = Vector3d.Cross(velocity, Vector3d.Cross(position, velocity)) / mu - position / position.Length;
            Vector3d otherFocus = -2.0 * elements.SemiMajorAxis * eccentricityVector; // the parent is at the origin (one focus)

            for (int i = 0; i < 120; i += 7)
            {
                double sum = path[i].Length + (path[i] - otherFocus).Length;
                Approx.Relative(2.0 * elements.SemiMajorAxis, sum, 1e-9, "sum of focal distances at point " + i);
            }
        }

        [Fact]
        public void ACircularOrbit_IsAnExactCircle()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            Vector3d position = world.Bodies[1].Position - world.Bodies[0].Position;
            Vector3d velocity = world.Bodies[1].Velocity - world.Bodies[0].Velocity;
            double mu = G * (TestSystems.SunMass + TestSystems.EarthMass);
            var path = new Vector3d[65];

            Assert.Equal(65, OrbitPath.Sample(position, velocity, mu, 64, path));
            for (int i = 0; i < 65; i++) Approx.Relative(position.Length, path[i].Length, 1e-6, "radius of point " + i);
        }

        [Fact]
        public void UnboundOrRadialMotion_HasNoCurve()
        {
            var path = new Vector3d[11];
            double mu = G * TestSystems.SunMass;
            Vector3d position = new Vector3d(TestSystems.AU, 0.0, 0.0);

            Assert.Equal(0, OrbitPath.Sample(position, new Vector3d(0.0, 0.0, 60000.0), mu, 10, path)); // faster than escape speed
            Assert.Equal(0, OrbitPath.Sample(position, new Vector3d(1000.0, 0.0, 0.0), mu, 10, path));   // straight at the Sun
            Assert.Equal(0, OrbitPath.Sample(Vector3d.Zero, new Vector3d(0.0, 0.0, 1.0), mu, 10, path));
        }

        [Fact]
        public void Arguments_AreValidated()
        {
            var path = new Vector3d[5];

            Assert.Throws<ArgumentNullException>(() => { OrbitPath.Sample(Vector3d.UnitX, Vector3d.UnitY, 1.0, 4, null); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitPath.Sample(Vector3d.UnitX, Vector3d.UnitY, 1.0, 2, path); });
            Assert.Throws<ArgumentException>(() => { OrbitPath.Sample(Vector3d.UnitX, Vector3d.UnitY, 1.0, 10, path); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitPath.Sample(Vector3d.UnitX, Vector3d.UnitY, 0.0, 4, path); });
        }

        [Fact]
        public void ForTheRealSystem_TheCurveThroughEarthHasTheRightSize()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false, maxTimeStep: 3600.0);
            Planet earth = system.GetPlanet("Earth");
            Vector3d position = earth.Position - system.Sun.Position;
            Vector3d velocity = earth.Velocity - system.Sun.Velocity;
            var path = new Vector3d[181];

            OrbitPath.Sample(position, velocity, G * (system.Sun.Mass + earth.Mass), 180, path);

            double smallest = double.MaxValue, largest = 0.0;
            for (int i = 0; i < 180; i++)
            {
                smallest = Math.Min(smallest, path[i].Length);
                largest = Math.Max(largest, path[i].Length);
            }

            Approx.Relative(0.9833 * TestSystems.AU, smallest, 3e-3, "closest point of Earth's orbit");
            Approx.Relative(1.0167 * TestSystems.AU, largest, 3e-3, "farthest point of Earth's orbit");
        }
    }
}
