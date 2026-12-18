using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Simulation;
using Xunit;

namespace SolarSystemSimulator.Tests.Simulation
{
    public class SimulationControllerTests
    {
        /// <summary>A wall clock that moves forward by a fixed amount each time it is read, so that timing is exact and repeatable.</summary>
        private sealed class FakeWallClock
        {
            private readonly double _tick;
            private double _now;

            public FakeWallClock(double tickSeconds)
            {
                _tick = tickSeconds;
            }

            public double Read()
            {
                _now += _tick;
                return _now;
            }
        }

        private static SimulationController CreateController(double tick = 1.0e-6)
        {
            var wall = new FakeWallClock(tick);
            return new SimulationController(SolarSystemFactory.Create(), null, null, wall.Read);
        }

        private static void RunFrames(SimulationController controller, int frames, double frameSeconds = 1.0 / 60.0)
        {
            for (int i = 0; i < frames; i++) controller.Update(frameSeconds);
        }

        [Fact]
        public void ItStartsAtTimeZero_WaitingForStart_AndTimeDoesNotMove()
        {
            SimulationController controller = CreateController();

            Assert.Equal(RunState.NotStarted, controller.State);
            RunFrames(controller, 30);
            Assert.Equal(0.0, controller.ElapsedSeconds);
        }

        [Fact]
        public void StartPauseResume_ControlWhetherTimeAdvances()
        {
            SimulationController controller = CreateController();

            controller.Start();
            Assert.Equal(RunState.Running, controller.State);
            RunFrames(controller, 30);
            double afterRunning = controller.ElapsedSeconds;
            Assert.True(afterRunning > 0.0, "time advances while running");

            controller.Pause();
            Assert.Equal(RunState.Paused, controller.State);
            RunFrames(controller, 30);
            Assert.Equal(afterRunning, controller.ElapsedSeconds);

            controller.Resume();
            Assert.Equal(RunState.Running, controller.State);
            RunFrames(controller, 30);
            Assert.True(controller.ElapsedSeconds > afterRunning, "time advances again after resume");
        }

        [Fact]
        public void TheCommandsThatDoNotApply_ChangeNothing()
        {
            SimulationController controller = CreateController();

            controller.Pause();
            Assert.Equal(RunState.NotStarted, controller.State);
            controller.Resume();
            Assert.Equal(RunState.NotStarted, controller.State);

            controller.Start();
            controller.Start();
            Assert.Equal(RunState.Running, controller.State);
            controller.Resume();
            Assert.Equal(RunState.Running, controller.State);
        }

        [Fact]
        public void TogglePause_WalksThroughTheStates()
        {
            SimulationController controller = CreateController();

            controller.TogglePause();
            Assert.Equal(RunState.Running, controller.State);
            controller.TogglePause();
            Assert.Equal(RunState.Paused, controller.State);
            controller.TogglePause();
            Assert.Equal(RunState.Running, controller.State);
        }

        [Fact]
        public void OneFrame_AdvancesTheSpeedTimesTheRealTime()
        {
            SimulationController controller = CreateController();
            controller.Start();

            double advanced = controller.Update(1.0 / 60.0);

            Approx.Relative(86400.0 / 60.0, advanced, 1e-9, "simulated seconds in one frame at 1 day/s");
            Approx.Relative(advanced, controller.ElapsedSeconds, 1e-12, "elapsed time");
        }

        [Fact]
        public void StepOnce_AdvancesExactlyOneStep_AndLeavesThePhysicsPaused()
        {
            SimulationController controller = CreateController();
            double step = controller.CurrentStepSeconds;

            double advanced = controller.StepOnce();

            Assert.Equal(step, advanced);
            Assert.Equal(step, controller.ElapsedSeconds);
            Assert.Equal(RunState.Paused, controller.State);

            controller.Start(); // not started any more: Start does nothing, Resume continues
            Assert.Equal(RunState.Paused, controller.State);
            controller.Resume();
            controller.StepOnce();
            Assert.Equal(RunState.Paused, controller.State);
            Approx.Relative(2.0 * step, controller.ElapsedSeconds, 1e-12, "two single steps");
        }

        [Fact]
        public void StepOnce_UsesTheStepOfTheCurrentSpeed()
        {
            SimulationController controller = CreateController();
            controller.Clock.SetPreset(5); // 1 year/s

            double advanced = controller.StepOnce();

            Approx.Relative(controller.StepPolicy.MaximumStep, advanced, 1e-12, "step at the fastest speed");
            Assert.True(advanced > controller.StepPolicy.BaseStep, "longer than the fine step");
        }

        [Fact]
        public void Reset_RestoresTheInitialConditions_AndWaits()
        {
            SolarSystem reference = SolarSystemFactory.Create();
            SimulationController controller = CreateController();
            int restored = 0;
            controller.StateRestored += () => restored++;

            controller.Clock.SetPreset(4);
            controller.Start();
            RunFrames(controller, 60);
            Assert.True(controller.ElapsedSeconds > 0.0);

            controller.Reset();

            Assert.Equal(RunState.NotStarted, controller.State);
            Assert.Equal(0.0, controller.ElapsedSeconds);
            Assert.Equal(1, restored);
            Assert.Equal(SimulationClock.Month, controller.Clock.SecondsPerSecond); // the speed is kept
            for (int i = 0; i < reference.World.Bodies.Count; i++)
            {
                Assert.True(reference.World.Bodies[i].Position == controller.System.World.Bodies[i].Position, "position of " + reference.World.Bodies[i].Name);
                Assert.True(reference.World.Bodies[i].Velocity == controller.System.World.Bodies[i].Velocity, "velocity of " + reference.World.Bodies[i].Name);
            }

            RunFrames(controller, 10);
            Assert.Equal(0.0, controller.ElapsedSeconds); // still waiting
        }

        [Fact]
        public void Restart_ReplaysTheSameMotion_AndRunsAtOnce()
        {
            SimulationController controller = CreateController();
            controller.Start();
            RunFrames(controller, 45);
            Vector3d earthFirstTime = controller.System.GetPlanet("Earth").Position;
            double elapsedFirstTime = controller.ElapsedSeconds;

            controller.Restart();
            Assert.Equal(RunState.Running, controller.State);
            Assert.Equal(0.0, controller.ElapsedSeconds);

            RunFrames(controller, 45);
            Assert.True(earthFirstTime == controller.System.GetPlanet("Earth").Position, "Earth in the same place after the same frames");
            Approx.Relative(elapsedFirstTime, controller.ElapsedSeconds, 1e-12, "the same elapsed time");
        }

        [Fact]
        public void ResetFromPaused_AndFromRunning_BothWork()
        {
            SimulationController controller = CreateController();
            controller.Start();
            RunFrames(controller, 10);

            controller.Reset(); // from running
            Assert.Equal(RunState.NotStarted, controller.State);

            controller.Start();
            RunFrames(controller, 10);
            controller.Pause();
            controller.Reset(); // from paused
            Assert.Equal(RunState.NotStarted, controller.State);
            Assert.Equal(0.0, controller.ElapsedSeconds);
        }

        [Fact]
        public void TheSimulationNeverAdvances_WhenItIsNotRunning()
        {
            SimulationController controller = CreateController();

            Assert.Equal(0.0, controller.Update(0.016));
            controller.Start();
            controller.Pause();
            Assert.Equal(0.0, controller.Update(0.016));
            controller.Reset();
            Assert.Equal(0.0, controller.Update(0.016));
        }

        [Fact]
        public void WhenTheComputerKeepsUp_TheAchievedSpeedEqualsTheRequestedSpeed()
        {
            SimulationController controller = CreateController(1.0e-6); // very fast machine
            controller.Clock.SetPreset(4); // 1 month/s
            controller.Start();

            RunFrames(controller, 240);

            Assert.False(controller.IsSpeedLimited);
            Approx.Relative(SimulationClock.Month, controller.AchievedSpeed, 0.02, "achieved speed");
        }

        [Fact]
        public void WhenTheComputerIsTooSlow_TheSpeedIsLimited_AndReportedHonestly()
        {
            SimulationController controller = CreateController(0.05); // every physics update "takes" 50 ms
            controller.Clock.SetPreset(5); // 1 year/s
            controller.Start();

            RunFrames(controller, 240);

            Assert.True(controller.IsSpeedLimited, "the speed should be reported as limited");
            Assert.True(controller.AchievedSpeed < 0.5 * controller.RequestedSpeed, "achieved speed is well below the requested one");
            Assert.True(controller.AchievedSpeed > 0.0, "but the simulation still moves");
            Assert.Equal(SimulationClock.Year, controller.RequestedSpeed);
        }

        [Fact]
        public void TheStepSize_DoesNotDependOnTheComputer()
        {
            SimulationController fast = CreateController(1.0e-6);
            SimulationController slow = CreateController(0.05);
            fast.Clock.SetPreset(5);
            slow.Clock.SetPreset(5);
            fast.Start();
            slow.Start();

            RunFrames(fast, 120);
            RunFrames(slow, 120);

            Assert.Equal(fast.CurrentStepSeconds, slow.CurrentStepSeconds);
            Assert.True(slow.ElapsedSeconds < fast.ElapsedSeconds, "the slow machine simulates less time, not coarser time");
        }

        [Fact]
        public void ARunAtOneYearPerSecond_StaysAccurate()
        {
            SimulationController controller = CreateController(1.0e-6);
            controller.Clock.SetPreset(5);
            var monitor = new ConservationMonitor(controller.System.World.Solver);
            monitor.Reset(controller.System.World.Bodies);
            controller.Start();

            RunFrames(controller, 120); // two real seconds
            monitor.Update(controller.System.World.Bodies);

            Assert.True(controller.ElapsedSeconds > 1.8 * SimulationClock.Year, "close to two simulated years");
            Assert.True(monitor.MaxAbsEnergyDrift < 1.0e-8, "energy drift " + monitor.MaxAbsEnergyDrift.ToString("E2"));
            Assert.Null(controller.ErrorMessage);
        }

        [Fact]
        public void ANumericalFailure_PausesTheSimulationAndSaysWhy_AndResetClearsIt()
        {
            SimulationController controller = CreateController();
            controller.System.GetPlanet("Earth").Velocity = new Vector3d(double.NaN, 0.0, 0.0);
            controller.Start();

            double advanced = controller.Update(1.0 / 60.0);

            Assert.Equal(0.0, advanced);
            Assert.Equal(RunState.Paused, controller.State);
            Assert.NotNull(controller.ErrorMessage);
            Assert.True(controller.ErrorMessage.Length > 0);

            controller.Reset();
            Assert.Null(controller.ErrorMessage);
            Assert.Equal(RunState.NotStarted, controller.State);
        }

        [Fact]
        public void InvalidInput_IsRejected()
        {
            SimulationController controller = CreateController();

            Assert.Throws<ArgumentOutOfRangeException>(() => { controller.Update(-0.1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { controller.Update(double.NaN); });
            Assert.Throws<ArgumentNullException>(() => { new SimulationController(null); });
        }
    }
}
