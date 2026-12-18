using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.UserInterface;
using Xunit;

namespace SolarSystemSimulator.Tests.UserInterface
{
    public class ControlActionsTests
    {
        private static SimulationController Create()
        {
            double now = 0.0;
            return new SimulationController(SolarSystemFactory.Create(), null, null, () => now += 1.0e-6);
        }

        [Fact]
        public void TheEnabledButtons_FollowTheRunState()
        {
            SimulationController c = Create();

            Assert.True(ControlActions.IsEnabled(ControlId.Start, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Pause, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Resume, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Reset, c)); // already at time zero
            Assert.True(ControlActions.IsEnabled(ControlId.Restart, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Step, c));

            c.Start();
            Assert.False(ControlActions.IsEnabled(ControlId.Start, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Pause, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Resume, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Reset, c));

            c.Pause();
            Assert.False(ControlActions.IsEnabled(ControlId.Start, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Pause, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Resume, c));
        }

        [Fact]
        public void ExactlyOneOfStartPauseResume_IsEnabled_InEveryState()
        {
            SimulationController c = Create();

            for (int pass = 0; pass < 3; pass++)
            {
                int enabled = 0;
                if (ControlActions.IsEnabled(ControlId.Start, c)) enabled++;
                if (ControlActions.IsEnabled(ControlId.Pause, c)) enabled++;
                if (ControlActions.IsEnabled(ControlId.Resume, c)) enabled++;
                Assert.Equal(1, enabled);
                c.TogglePause();
            }
        }

        [Fact]
        public void SlowerAndFaster_AreDisabledAtTheEndsOfTheSpeedLadder()
        {
            SimulationController c = Create();

            c.Clock.SetPreset(0);
            Assert.False(ControlActions.IsEnabled(ControlId.Slower, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Faster, c));

            c.Clock.SetPreset(SimulationClock.SpeedLadder.Length - 1);
            Assert.True(ControlActions.IsEnabled(ControlId.Slower, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Faster, c));
        }

        [Fact]
        public void ApplyingTheButtons_DrivesTheSimulation()
        {
            SimulationController c = Create();

            Assert.True(ControlActions.Apply(ControlId.Start, c));
            Assert.Equal(RunState.Running, c.State);
            Assert.True(ControlActions.Apply(ControlId.Pause, c));
            Assert.Equal(RunState.Paused, c.State);
            Assert.True(ControlActions.Apply(ControlId.Resume, c));
            Assert.Equal(RunState.Running, c.State);

            c.Update(1.0 / 60.0);
            Assert.True(c.ElapsedSeconds > 0.0);
            Assert.True(ControlActions.Apply(ControlId.Reset, c));
            Assert.Equal(RunState.NotStarted, c.State);
            Assert.Equal(0.0, c.ElapsedSeconds);

            Assert.True(ControlActions.Apply(ControlId.Restart, c));
            Assert.Equal(RunState.Running, c.State);

            Assert.True(ControlActions.Apply(ControlId.Step, c));
            Assert.Equal(RunState.Paused, c.State);
        }

        [Fact]
        public void ThePresetButtons_SelectTheMatchingSpeed()
        {
            SimulationController c = Create();
            ControlId[] ids =
            {
                ControlId.Preset1Second, ControlId.Preset1Minute, ControlId.Preset1Hour,
                ControlId.Preset1Day, ControlId.Preset1Month, ControlId.Preset1Year
            };

            for (int i = 0; i < ids.Length; i++)
            {
                Assert.True(ControlActions.Apply(ids[i], c));
                Assert.Equal(SimulationClock.SpeedLadder[i], c.Clock.SecondsPerSecond);
                Assert.True(ControlActions.IsHighlighted(ids[i], c, false), "preset " + i + " is highlighted when selected");
                for (int j = 0; j < ids.Length; j++)
                {
                    if (j != i) Assert.False(ControlActions.IsHighlighted(ids[j], c, false), "preset " + j + " is not highlighted");
                }
            }
        }

        [Fact]
        public void FasterAndSlowerButtons_MoveAlongThePresets()
        {
            SimulationController c = Create();
            c.Clock.SetPreset(3);

            ControlActions.Apply(ControlId.Faster, c);
            Assert.Equal(SimulationClock.Month, c.Clock.SecondsPerSecond);
            ControlActions.Apply(ControlId.Slower, c);
            ControlActions.Apply(ControlId.Slower, c);
            Assert.Equal(3600.0, c.Clock.SecondsPerSecond);
        }

        [Fact]
        public void ACustomSpeed_HighlightsTheCustomButton_NotAPreset()
        {
            SimulationController c = Create();
            c.Clock.SecondsPerSecond = 5.0 * 86400.0;

            Assert.True(ControlActions.IsHighlighted(ControlId.CustomSpeed, c, false));
            Assert.False(ControlActions.IsHighlighted(ControlId.Preset1Day, c, false));

            c.Clock.SetPreset(3);
            Assert.False(ControlActions.IsHighlighted(ControlId.CustomSpeed, c, false));
            Assert.True(ControlActions.IsHighlighted(ControlId.CustomSpeed, c, true), "highlighted while typing");
        }

        [Fact]
        public void TheCustomSpeedAndSwitchButtons_AreLeftToTheGame()
        {
            SimulationController c = Create();

            Assert.False(ControlActions.Apply(ControlId.CustomSpeed, c));
            Assert.False(ControlActions.Apply(ControlId.ToggleOrbits, c));
            Assert.False(ControlActions.Apply(ControlId.ToggleMoonLabels, c));
            Assert.False(ControlActions.Apply(ControlId.TogglePlanetLabels, c));
            Assert.False(ControlActions.Apply(ControlId.ToggleVelocity, c));
            Assert.False(ControlActions.Apply(ControlId.ToggleForce, c));
            Assert.False(ControlActions.Apply(ControlId.ToggleInfo, c));
            Assert.False(ControlActions.Apply(ControlId.None, c));
            Assert.Equal(RunState.NotStarted, c.State);
        }

        [Fact]
        public void ADisabledButton_DoesNothing_WhenClicked()
        {
            SimulationController c = Create();
            int restored = 0;
            c.StateRestored += () => restored++;

            Assert.True(ControlActions.Apply(ControlId.Pause, c));   // nothing running
            Assert.True(ControlActions.Apply(ControlId.Resume, c));  // nothing paused
            Assert.True(ControlActions.Apply(ControlId.Reset, c));   // already at time zero
            Assert.Equal(RunState.NotStarted, c.State);
            Assert.Equal(0, restored);
        }

        [Fact]
        public void AfterAFailure_StartResumeAndStepAreDisabled_UntilResetOrRestart()
        {
            SimulationController c = Create();
            c.System.GetPlanet("Earth").Velocity = new Vector3d(double.NaN, 0.0, 0.0);
            c.Start();
            c.Update(1.0 / 60.0);
            Assert.NotNull(c.ErrorMessage);

            Assert.False(ControlActions.IsEnabled(ControlId.Resume, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Step, c));
            Assert.False(ControlActions.IsEnabled(ControlId.Start, c));
            c.Resume();
            Assert.Equal(RunState.Paused, c.State);
            Assert.Equal(0.0, c.StepOnce());

            Assert.True(ControlActions.IsEnabled(ControlId.Restart, c));
            Assert.True(ControlActions.IsEnabled(ControlId.Reset, c));
            ControlActions.Apply(ControlId.Reset, c);
            Assert.Null(c.ErrorMessage);
            Assert.True(ControlActions.IsEnabled(ControlId.Start, c));
        }

        [Fact]
        public void NullArguments_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => { ControlActions.IsEnabled(ControlId.Start, null); });
            Assert.Throws<ArgumentNullException>(() => { ControlActions.Apply(ControlId.Start, null); });
            Assert.Throws<ArgumentNullException>(() => { ControlActions.IsHighlighted(ControlId.Start, null, false); });
        }
    }
}
