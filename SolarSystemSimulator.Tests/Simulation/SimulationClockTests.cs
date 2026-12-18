using System;
using SolarSystemSimulator.Simulation;
using Xunit;

namespace SolarSystemSimulator.Tests.Simulation
{
    public class SimulationClockTests
    {
        [Fact]
        public void StartsAtOneDayPerSecond()
        {
            var clock = new SimulationClock();

            Assert.Equal(86400.0, clock.SecondsPerSecond);
            Assert.Equal("1 day/s", clock.Describe());
            Assert.Equal(SimulationClock.DefaultSpeedIndex, clock.PresetIndex);
            Assert.False(clock.IsCustomSpeed);
        }

        [Fact]
        public void ThePresets_AreTheSixSpeedsOfTheSpecification()
        {
            // 1 s, 1 min, 1 h, 1 day, 1 month (a twelfth of a Julian year), 1 year (Julian), per real second.
            Assert.Equal(6, SimulationClock.SpeedLadder.Length);
            Assert.Equal(1.0, SimulationClock.SpeedLadder[0]);
            Assert.Equal(60.0, SimulationClock.SpeedLadder[1]);
            Assert.Equal(3600.0, SimulationClock.SpeedLadder[2]);
            Assert.Equal(86400.0, SimulationClock.SpeedLadder[3]);
            Approx.Relative(2629800.0, SimulationClock.SpeedLadder[4], 1e-12, "one month");
            Approx.Relative(31557600.0, SimulationClock.SpeedLadder[5], 1e-12, "one year");
            Assert.Equal(SimulationClock.SpeedLadder.Length, SimulationClock.PresetNames.Length);
        }

        [Fact]
        public void SimulatedTime_IsRealTimeTimesSpeed()
        {
            var clock = new SimulationClock();

            Approx.Relative(86400.0 / 60.0, clock.SimulatedSecondsFor(1.0 / 60.0), 1e-12, "one frame at 1 day/s");
            clock.Faster();
            Approx.Relative(SimulationClock.Month / 60.0, clock.SimulatedSecondsFor(1.0 / 60.0), 1e-12, "one frame at 1 month/s");
            Assert.Equal(0.0, clock.SimulatedSecondsFor(0.0));
        }

        [Fact]
        public void LongStalls_AreCapped_SoTheSimulationNeverLurches()
        {
            var clock = new SimulationClock();

            Approx.Relative(SimulationClock.MaxRealSecondsPerUpdate * clock.SecondsPerSecond, clock.SimulatedSecondsFor(30.0), 1e-12, "a 30 s stall");
        }

        [Fact]
        public void TheSpeedLadder_IsIncreasing_AndTheEndsAreRespected()
        {
            for (int i = 1; i < SimulationClock.SpeedLadder.Length; i++)
            {
                Assert.True(SimulationClock.SpeedLadder[i] > SimulationClock.SpeedLadder[i - 1], "ladder step " + i);
            }

            var clock = new SimulationClock();
            for (int i = 0; i < 20; i++) clock.Faster();
            Assert.True(clock.IsAtMaximumSpeed);
            Assert.Equal(SimulationClock.MaximumSpeed, clock.SecondsPerSecond);

            for (int i = 0; i < 20; i++) clock.Slower();
            Assert.True(clock.IsAtMinimumSpeed);
            Assert.Equal(1.0, clock.SecondsPerSecond);
        }

        [Fact]
        public void CustomSpeeds_AreAccepted_AndFasterSlowerMoveToTheNeighbouringPreset()
        {
            var clock = new SimulationClock();

            clock.SecondsPerSecond = 90.0; // between 1 min and 1 h
            Assert.True(clock.IsCustomSpeed);
            Assert.Equal(-1, clock.PresetIndex);

            clock.Faster();
            Assert.Equal(3600.0, clock.SecondsPerSecond);

            clock.SecondsPerSecond = 90.0;
            clock.Slower();
            Assert.Equal(60.0, clock.SecondsPerSecond);

            clock.SetPreset(1);
            Assert.Equal(60.0, clock.SecondsPerSecond);
            Assert.False(clock.IsCustomSpeed);
        }

        [Fact]
        public void CustomSpeedBelowTheMinimumOrAboveTheMaximum_IsRejected()
        {
            var clock = new SimulationClock();

            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SecondsPerSecond = 0.01; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SecondsPerSecond = 2.0 * SimulationClock.Year; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SecondsPerSecond = double.NaN; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SecondsPerSecond = double.PositiveInfinity; });
            Assert.Equal(86400.0, clock.SecondsPerSecond); // unchanged after the failures
        }

        [Fact]
        public void Describe_UsesTheLargestSensibleUnit()
        {
            Assert.Equal("1 second/s", SimulationClock.Describe(1.0));
            Assert.Equal("1 minute/s", SimulationClock.Describe(60.0));
            Assert.Equal("1 hour/s", SimulationClock.Describe(3600.0));
            Assert.Equal("6 hours/s", SimulationClock.Describe(6.0 * 3600.0));
            Assert.Equal("1 day/s", SimulationClock.Describe(86400.0));
            Assert.Equal("2.5 days/s", SimulationClock.Describe(2.5 * 86400.0));
            Assert.Equal("1 month/s", SimulationClock.Describe(SimulationClock.Month));
            Assert.Equal("1 year/s", SimulationClock.Describe(SimulationClock.Year));
            Assert.Equal("30 minutes/s", SimulationClock.Describe(1800.0));
            Assert.Equal("0.1 seconds/s", SimulationClock.Describe(0.1));
            Assert.Equal("?", SimulationClock.Describe(double.NaN));
        }

        [Fact]
        public void InvalidInput_IsRejected()
        {
            var clock = new SimulationClock();

            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SimulatedSecondsFor(-1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SimulatedSecondsFor(double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SetPreset(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { clock.SetPreset(SimulationClock.SpeedLadder.Length); });
        }
    }
}
