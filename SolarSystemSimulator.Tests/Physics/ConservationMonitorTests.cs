using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    public class ConservationMonitorTests
    {
        private const double G = 6.67430e-11;

        [Fact]
        public void CircularOrbit_HasTheAnalyticEnergyAndAngularMomentum()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            var monitor = new ConservationMonitor(world.Solver);

            monitor.Reset(world.Bodies);

            double m1 = TestSystems.SunMass;
            double m2 = TestSystems.EarthMass;
            double a = TestSystems.AU;
            double mu = G * (m1 + m2);
            double reducedMass = m1 * m2 / (m1 + m2);

            // Circular orbit in the barycentre frame: E = -G m1 m2 / (2 a), L = reduced mass x sqrt(mu a).
            Approx.Relative(-G * m1 * m2 / (2.0 * a), monitor.Baseline.TotalEnergy, 1e-9, "total energy");
            Approx.Relative(reducedMass * Math.Sqrt(mu * a), monitor.Baseline.AngularMomentum.Length, 1e-9, "angular momentum");
            Assert.True(monitor.Baseline.AngularMomentum.Y > 0.0, "angular momentum points along +Y");
            Assert.True(monitor.Baseline.KineticEnergy > 0.0 && monitor.Baseline.PotentialEnergy < 0.0, "signs of T and U");
            Approx.Relative(-0.5 * monitor.Baseline.PotentialEnergy, monitor.Baseline.KineticEnergy, 1e-9, "virial theorem: T = -U/2");
        }

        [Fact]
        public void Drift_IsZeroAtTheBaseline_AndAppearsWhenTheStateIsDisturbed()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            var monitor = new ConservationMonitor(world.Solver);
            monitor.Reset(world.Bodies);
            monitor.Update(world.Bodies);

            Approx.Absolute(0.0, monitor.EnergyDrift, 0.0, "energy drift at baseline");
            Approx.Absolute(0.0, monitor.AngularMomentumDrift, 0.0, "angular momentum drift at baseline");
            Approx.Absolute(0.0, monitor.MomentumDrift, 0.0, "momentum drift at baseline");

            world.Bodies[1].Velocity = world.Bodies[1].Velocity * 1.1; // an unphysical kick
            monitor.Update(world.Bodies);

            Assert.True(monitor.EnergyDrift > 0.05, "energy rose: " + monitor.EnergyDrift.ToString("E2"));
            Assert.True(monitor.AngularMomentumDrift > 0.05, "angular momentum changed");
            Assert.True(monitor.MomentumDrift > 1e-3, "momentum no longer zero");
            Assert.True(monitor.MaxAbsEnergyDrift >= Math.Abs(monitor.EnergyDrift), "running maximum is tracked");
        }

        [Fact]
        public void Update_RequiresABaseline()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            var monitor = new ConservationMonitor(world.Solver);

            Assert.Throws<InvalidOperationException>(() => { monitor.Update(world.Bodies); });
            Assert.Throws<ArgumentNullException>(() => { new ConservationMonitor(null); });
        }

        [Fact]
        public void SystemMeasurements_ComputeCentreOfMassAndMomentum()
        {
            Planet a = TestBodies.At("a", 3.0, new Vector3d(0, 0, 0));
            Planet b = TestBodies.At("b", 1.0, new Vector3d(4, 0, 0));
            a.Velocity = new Vector3d(0, 1, 0);
            b.Velocity = new Vector3d(0, 5, 0);
            var bodies = new CelestialBody[] { a, b };

            Assert.Equal(new Vector3d(1, 0, 0), SystemMeasurements.CenterOfMass(bodies));
            Assert.Equal(new Vector3d(0, 8, 0), SystemMeasurements.TotalMomentum(bodies));
            Assert.Equal(new Vector3d(0, 2, 0), SystemMeasurements.CenterOfMassVelocity(bodies));
            Approx.Absolute(4.0, SystemMeasurements.TotalMass(bodies), 0.0, "total mass");
            // L = m (r x v) summed about the origin: b contributes 1 x (4,0,0)x(0,5,0) = (0,0,20).
            Assert.Equal(new Vector3d(0, 0, 20), SystemMeasurements.TotalAngularMomentum(bodies));
        }
    }
}
