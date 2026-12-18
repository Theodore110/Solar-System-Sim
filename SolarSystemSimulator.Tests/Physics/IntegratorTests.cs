using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>
    /// Stage 3 tests of the numerical integration itself (test item 8): the scheme must be second-order,
    /// time-reversible, and far better behaved than explicit Euler on a bound orbit.
    /// </summary>
    public class IntegratorTests
    {
        [Fact]
        public void FreeParticle_MovesInAStraightLineAtConstantVelocity()
        {
            var solver = new GravitySolver();
            var integrator = new VelocityVerletIntegrator();
            Planet probe = TestBodies.At("probe", 1000.0, Vector3d.Zero);
            probe.Velocity = new Vector3d(1000.0, -500.0, 200.0);
            var bodies = new CelestialBody[] { probe };

            for (int i = 0; i < 1000; i++) integrator.Step(bodies, solver, 60.0);

            double t = 60000.0;
            Approx.Relative(1000.0 * t, probe.Position.X, 1e-12, "x");
            Approx.Relative(500.0 * t, -probe.Position.Y, 1e-12, "y");
            Approx.Relative(200.0 * t, probe.Position.Z, 1e-12, "z");
            Assert.Equal(new Vector3d(1000.0, -500.0, 200.0), probe.Velocity);
        }

        [Fact]
        public void VelocityVerlet_IsSecondOrderAccurate()
        {
            // Exact two-body solution for a circular orbit: relative position a (cos wt, 0, -sin wt),
            // with w = sqrt(G (M+m) / a^3). Halving the step should cut the error by about 4.
            double total = 30.0 * 86400.0;
            double errorCoarse = PositionErrorAfter(21600.0, total);
            double errorMedium = PositionErrorAfter(10800.0, total);
            double errorFine = PositionErrorAfter(5400.0, total);

            double ratio1 = errorCoarse / errorMedium;
            double ratio2 = errorMedium / errorFine;
            Assert.True(ratio1 > 3.6 && ratio1 < 4.4, "halving dt (6h -> 3h) should divide the error by ~4, got " + ratio1.ToString("F3"));
            Assert.True(ratio2 > 3.6 && ratio2 < 4.4, "halving dt (3h -> 1.5h) should divide the error by ~4, got " + ratio2.ToString("F3"));
            Assert.True(errorFine < errorCoarse, "smaller steps must be more accurate");
        }

        private static double PositionErrorAfter(double dt, double totalTime)
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            CelestialBody sun = world.Bodies[0];
            CelestialBody earth = world.Bodies[1];
            var integrator = new VelocityVerletIntegrator();

            int steps = (int)Math.Round(totalTime / dt);
            for (int i = 0; i < steps; i++) integrator.Step(world.Bodies, world.Solver, dt);

            double mu = OrbitalMechanics.TwoBodyMu(sun, earth);
            double a = TestSystems.AU;
            double w = Math.Sqrt(mu / (a * a * a));
            double t = steps * dt;
            var expected = new Vector3d(a * Math.Cos(w * t), 0.0, -a * Math.Sin(w * t));

            return ((earth.Position - sun.Position) - expected).Length;
        }

        [Fact]
        public void VelocityVerlet_IsTimeReversible()
        {
            // Run forward, flip every velocity, run the same number of steps: the system must retrace
            // its path back to the start (to rounding error). Explicit Euler cannot do this.
            PhysicsWorld world = TestSystems.SunEarth(0.3);
            var integrator = new VelocityVerletIntegrator();
            Vector3d startEarth = world.Bodies[1].Position;
            Vector3d startSun = world.Bodies[0].Position;
            Vector3d startVelocity = world.Bodies[1].Velocity;

            for (int i = 0; i < 1000; i++) integrator.Step(world.Bodies, world.Solver, 3600.0);
            Assert.True((world.Bodies[1].Position - startEarth).Length > 1e9, "the orbit really did move");

            foreach (CelestialBody body in world.Bodies) body.Velocity = -body.Velocity;
            for (int i = 0; i < 1000; i++) integrator.Step(world.Bodies, world.Solver, 3600.0);

            Assert.True((world.Bodies[1].Position - startEarth).Length < 1.0, "Earth is back within 1 m after 1.5e11 m of travel");
            Assert.True((world.Bodies[0].Position - startSun).Length < 1e-3, "Sun is back within 1 mm");
            Approx.Absolute(0.0, (-world.Bodies[1].Velocity - startVelocity).Length, 1e-6, "velocity retraced (m/s)");
        }

        [Fact]
        public void ExplicitEuler_DriftsFarMoreThanVelocityVerlet_OnTheSameOrbit()
        {
            // 100 steps per orbit, one full orbit.
            double period = OrbitalMechanics.Period(
                PhysicsConstants.GravitationalConstant * (TestSystems.SunMass + TestSystems.EarthMass), TestSystems.AU);
            double dt = period / 100.0;

            OrbitVerificationReport verlet = OrbitVerification.RunTwoBody(
                TestSystems.SunMass, TestSystems.EarthMass, TestSystems.AU, 0.0, dt, 1, new VelocityVerletIntegrator());
            OrbitVerificationReport euler = OrbitVerification.RunTwoBody(
                TestSystems.SunMass, TestSystems.EarthMass, TestSystems.AU, 0.0, dt, 1, new ExplicitEulerIntegrator());

            Assert.True(verlet.MaxAbsEnergyDrift < 5e-3, "Verlet energy stays bounded: " + verlet.MaxAbsEnergyDrift.ToString("E2"));
            Assert.True(Math.Abs(euler.FinalEnergyDrift) > 0.05, "Euler gains a large amount of energy: " + euler.FinalEnergyDrift.ToString("E2"));
            Assert.True(
                Math.Abs(euler.FinalEnergyDrift) > 50.0 * verlet.MaxAbsEnergyDrift,
                "Euler drift " + euler.FinalEnergyDrift.ToString("E2") + " vs Verlet " + verlet.MaxAbsEnergyDrift.ToString("E2"));
            Assert.True(euler.ReturnErrorFraction > 20.0 * verlet.ReturnErrorFraction, "Euler's orbit fails to close");
        }

        [Fact]
        public void Step_RejectsInvalidArguments()
        {
            var solver = new GravitySolver();
            var bodies = new CelestialBody[] { TestBodies.At("a", 1e24, Vector3d.Zero) };

            foreach (IIntegrator integrator in new IIntegrator[] { new VelocityVerletIntegrator(), new ExplicitEulerIntegrator() })
            {
                Assert.Throws<ArgumentNullException>(() => { integrator.Step(null, solver, 1.0); });
                Assert.Throws<ArgumentNullException>(() => { integrator.Step(bodies, null, 1.0); });
                Assert.Throws<ArgumentOutOfRangeException>(() => { integrator.Step(bodies, solver, 0.0); });
                Assert.Throws<ArgumentOutOfRangeException>(() => { integrator.Step(bodies, solver, double.NaN); });
                Assert.Throws<ArgumentOutOfRangeException>(() => { integrator.Step(bodies, solver, double.PositiveInfinity); });
            }
        }

        [Fact]
        public void Invalidate_ForcesAccelerationsToBeRecomputedAfterAnExternalChange()
        {
            PhysicsWorld x = TestSystems.SunEarth(0.2);
            PhysicsWorld y = TestSystems.SunEarth(0.2);
            PhysicsWorld z = TestSystems.SunEarth(0.2);
            var integratorX = new VelocityVerletIntegrator();
            var integratorZ = new VelocityVerletIntegrator();

            for (int i = 0; i < 10; i++)
            {
                integratorX.Step(x.Bodies, x.Solver, 3600.0);
                integratorZ.Step(z.Bodies, z.Solver, 3600.0);
            }

            TestSystems.CopyState(x.Bodies, y.Bodies);
            Vector3d jump = new Vector3d(1e9, 0, 0); // teleport Earth in all three worlds
            x.Bodies[1].Position += jump;
            y.Bodies[1].Position += jump;
            z.Bodies[1].Position += jump;

            integratorX.Invalidate();                       // informed of the change
            var integratorY = new VelocityVerletIntegrator(); // brand new: nothing cached
            // integratorZ is NOT told: it will reuse accelerations from before the jump

            integratorX.Step(x.Bodies, x.Solver, 3600.0);
            integratorY.Step(y.Bodies, y.Solver, 3600.0);
            integratorZ.Step(z.Bodies, z.Solver, 3600.0);

            Assert.Equal(y.Bodies[1].Position, x.Bodies[1].Position);
            Assert.Equal(y.Bodies[1].Velocity, x.Bodies[1].Velocity);
            Assert.True(z.Bodies[1].Velocity != x.Bodies[1].Velocity, "a stale cache gives a different (wrong) result");
        }
    }
}
