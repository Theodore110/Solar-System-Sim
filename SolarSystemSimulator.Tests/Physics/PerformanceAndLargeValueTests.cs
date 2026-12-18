using System;
using System.Runtime.CompilerServices;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.Trajectories;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>
    /// The performance requirements that can be checked without a stopwatch: the simulation loop allocates nothing on the heap
    /// (so it never causes garbage-collection pauses), event subscriptions are released, and the physics copes with astronomical
    /// magnitudes. (Speed is measured by the benchmark program, because timing assertions are unreliable on shared machines.)
    /// </summary>
    public class PerformanceAndLargeValueTests
    {
        // A few bytes can come from the runtime itself (for example tiered compilation bookkeeping). A per-step allocation would
        // add up to tens of kilobytes over the thousand steps measured, so this limit still catches it.
        private const long AllowedBytes = 1024;

        [Fact]
        public void TheIntegrationLoop_AllocatesNothing_EvenWithTrailsBeingRecorded()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.MaxSubstepsPerAdvance = 5000;
                system.World.Advance(86400.0); // warm-up: the first calls compile code and size internal buffers

                long before = GC.GetAllocatedBytesForCurrentThread();
                double advanced = system.World.Advance(1000.0 * system.World.MaxTimeStep);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.True(advanced >= 999.0 * system.World.MaxTimeStep, "about a thousand steps were taken");
                Assert.True(allocated <= AllowedBytes, "the integration loop allocated " + allocated + " bytes in a thousand steps");
            }
        }

        [Fact]
        public void TheGravitySolver_AllocatesNothing()
        {
            SolarSystem system = SolarSystemFactory.Create();
            system.World.Solver.ComputeAccelerations(system.World.Bodies); // warm-up

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) system.World.Solver.ComputeAccelerations(system.World.Bodies);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.True(allocated <= AllowedBytes, "2000 force evaluations allocated " + allocated + " bytes");
        }

        [Fact]
        public void TheControllersFrameUpdate_AllocatesNothing_AtTheSlowestAndFastestSpeeds()
        {
            double now = 0.0;
            var controller = new SimulationController(SolarSystemFactory.Create(), null, null, () => now += 1.0e-6);
            controller.Start();

            foreach (int preset in new[] { 0, 3, 5 })
            {
                controller.Clock.SetPreset(preset);
                for (int i = 0; i < 120; i++) controller.Update(1.0 / 60.0); // warm-up and let the step budget settle

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 300; i++) controller.Update(1.0 / 60.0);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.True(allocated <= AllowedBytes, "300 frames at preset " + preset + " allocated " + allocated + " bytes");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference CreateController(SolarSystem system, bool dispose)
        {
            var controller = new SimulationController(system);
            if (dispose) controller.Dispose();
            return new WeakReference(controller);
        }

        [Fact]
        public void ADisposedController_CanBeCollected_ButOneThatIsNotDisposedIsKeptAliveByTheWorld()
        {
            SolarSystem system = SolarSystemFactory.Create();

            WeakReference disposed = CreateController(system, true);
            WeakReference notDisposed = CreateController(system, false);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(disposed.IsAlive, "after Dispose nothing in the world refers to the controller");
            Assert.True(notDisposed.IsAlive, "the world's event keeps an undisposed controller alive: this is why Dispose exists");
            GC.KeepAlive(system);
        }

        [Fact]
        public void Disposing_StopsTheControllerCountingSteps_WithoutBreakingTheWorld()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var controller = new SimulationController(system);
            controller.Dispose();

            system.World.Advance(3600.0); // still works, and nothing refers to the controller any more

            Assert.True(system.World.ElapsedSeconds > 0.0);
        }

        [Fact]
        public void AstronomicalDistances_DoNotOverflowOrProduceNaN()
        {
            // 1e150 m is far beyond the universe; the force law squares and cubes it (1e450), which overflows a double,
            // yet the acceleration must come out as a clean zero rather than NaN or infinity.
            var world = new PhysicsWorld();
            var star = new Star("Star", 2.0e30, 7.0e8, BodyColor.White);
            var far = new Planet("Far", 1.0e24, 1.0e6, BodyColor.White, star) { Position = new Vector3d(1.0e150, 0.0, 0.0) };
            world.AddBody(star);
            world.AddBody(far);

            world.Solver.ComputeAccelerations(world.Bodies);

            Assert.True(far.Acceleration.IsFinite, "far body acceleration is finite");
            Assert.Equal(0.0, far.Acceleration.Length);
            Assert.True(double.IsFinite(world.Solver.PotentialEnergy(world.Bodies)), "potential energy is finite");
        }

        [Fact]
        public void NeptunesOrbit_ClosesAfterOneYear_AtTheScaleOfFourAndAHalfBillionKilometres()
        {
            // A two-body Sun-Neptune system with real masses and distances. Positions are about 4.5e12 m, and one orbit is
            // 5.2e9 s. Double precision keeps the closure error far below a thousandth of the orbit.
            var world = new PhysicsWorld { MaxTimeStep = 86400.0 };
            var sun = new Star("Sun", 1.98847e30, 6.957e8, BodyColor.White);
            var neptune = new Planet("Neptune", 1.02413e26, 2.4622e7, BodyColor.White, sun);
            double a = 30.07 * PhysicsConstants.AstronomicalUnit;
            OrbitalMechanics.PlaceAtPeriapsis(neptune, sun, a, 0.0);
            world.AddBody(sun);
            world.AddBody(neptune);
            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();
            var monitor = new ConservationMonitor(world.Solver);
            monitor.Reset(world.Bodies);

            Vector3d start = neptune.Position - sun.Position;
            double period = OrbitalMechanics.Period(OrbitalMechanics.TwoBodyMu(sun, neptune), a);
            double elapsed = 0.0;
            while (elapsed < period - 1.0)
            {
                double chunk = Math.Min(30.0 * 86400.0, period - elapsed);
                elapsed += world.Advance(chunk);
                monitor.Update(world.Bodies);
            }

            double closure = Vector3d.Distance(neptune.Position - sun.Position, start) / a;
            Assert.True(closure < 1.0e-3, "Neptune is " + closure.ToString("E2") + " of its orbit radius from where it started");
            Assert.True(monitor.MaxAbsEnergyDrift < 1.0e-8, "energy drift " + monitor.MaxAbsEnergyDrift.ToString("E2"));
        }

        [Fact]
        public void ThePhysicsWorldRefusesToContinue_RatherThanDrawingGarbage_WhenValuesOverflow()
        {
            var world = new PhysicsWorld { MaxTimeStep = 100.0 };
            var star = new Star("Star", 2.0e30, 7.0e8, BodyColor.White);
            var runaway = new Planet("Runaway", 1.0e24, 1.0e6, BodyColor.White, star)
            {
                Position = new Vector3d(1.5e11, 0.0, 0.0),
                Velocity = new Vector3d(1.0e307, 0.0, 0.0)
            };
            world.AddBody(star);
            world.AddBody(runaway);

            Assert.Throws<InvalidOperationException>(() => { world.Advance(1000.0); });
        }
    }
}
