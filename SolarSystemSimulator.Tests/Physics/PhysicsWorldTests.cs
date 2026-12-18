using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    public class PhysicsWorldTests
    {
        [Fact]
        public void Advance_SplitsTimeIntoEqualSubsteps_NoLongerThanTheMaximum()
        {
            PhysicsWorld split = TestSystems.SunEarth(0.0167, maxTimeStep: 3600.0);
            PhysicsWorld manual = TestSystems.SunEarth(0.0167, maxTimeStep: 3600.0);

            double advanced = split.Advance(86400.0); // 24 substeps of exactly one hour
            for (int i = 0; i < 24; i++) manual.Step(3600.0);

            Approx.Relative(86400.0, advanced, 1e-12, "time advanced");
            Approx.Relative(86400.0, split.ElapsedSeconds, 1e-12, "elapsed clock");
            Assert.Equal(manual.Bodies[1].Position, split.Bodies[1].Position);
            Assert.Equal(manual.Bodies[1].Velocity, split.Bodies[1].Velocity);
        }

        [Fact]
        public void Advance_HandlesTimesThatAreNotAMultipleOfTheMaximumStep()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0, maxTimeStep: 600.0);

            double advanced = world.Advance(1000.0); // 2 substeps of 500 s

            Approx.Relative(1000.0, advanced, 1e-12, "time advanced");
            Approx.Relative(1000.0, world.ElapsedSeconds, 1e-12, "elapsed clock");
        }

        [Fact]
        public void Advance_LimitsTheWorkPerCall_AndReportsWhatItActuallySimulated()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0, maxTimeStep: 3600.0);
            world.MaxSubstepsPerAdvance = 10;

            double advanced = world.Advance(1.0e6); // would need 278 substeps

            Approx.Relative(36000.0, advanced, 1e-12, "capped at 10 substeps of 3600 s");
            Approx.Relative(36000.0, world.ElapsedSeconds, 1e-12, "elapsed clock");
        }

        [Fact]
        public void ResetToInitialState_RestoresTheStartAndReplaysIdentically()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0167);
            Vector3d startPosition = world.Bodies[1].Position;
            Vector3d startVelocity = world.Bodies[1].Velocity;

            world.Advance(5.0 * 86400.0);
            Vector3d firstRun = world.Bodies[1].Position;
            Assert.True((firstRun - startPosition).Length > 1e9, "it moved");

            world.ResetToInitialState();
            Assert.Equal(startPosition, world.Bodies[1].Position);
            Assert.Equal(startVelocity, world.Bodies[1].Velocity);
            Approx.Absolute(0.0, world.ElapsedSeconds, 0.0, "clock restarts at zero");

            world.Advance(5.0 * 86400.0);
            Assert.Equal(firstRun, world.Bodies[1].Position); // deterministic: same inputs, same result
        }

        [Fact]
        public void Advance_AlsoTurnsTheBodies()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            world.Bodies[1].RotationPeriod = 86400.0;

            world.Advance(43200.0);

            Approx.Absolute(Math.PI, world.Bodies[1].RotationAngle, 1e-9, "half a day is half a turn");
        }

        [Fact]
        public void World_RejectsInvalidInput()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);

            Assert.Throws<ArgumentNullException>(() => { world.AddBody(null); });
            Assert.Throws<ArgumentException>(() => { world.AddBody(world.Bodies[0]); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { world.Advance(-1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { world.Advance(double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { world.MaxTimeStep = 0.0; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { world.MaxSubstepsPerAdvance = 0; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { world.Step(0.0); });
            Approx.Absolute(0.0, world.Advance(0.0), 0.0, "advancing zero time does nothing");
        }

        [Fact]
        public void World_ReportsNumericalBreakdown_InsteadOfSilentlyProducingNaN()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0);
            world.Bodies[1].Velocity = new Vector3d(double.NaN, 0.0, 0.0);

            Assert.Throws<InvalidOperationException>(() => { world.Step(3600.0); });
        }
    }
}
