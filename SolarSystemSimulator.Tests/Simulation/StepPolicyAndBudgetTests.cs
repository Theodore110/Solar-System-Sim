using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Simulation;
using Xunit;

namespace SolarSystemSimulator.Tests.Simulation
{
    public class StepPolicyTests
    {
        [Fact]
        public void SlowSpeeds_UseTheBaseStep_AndFastSpeedsTheMaximum()
        {
            var policy = new StepPolicy(55.0, 248.0);

            Assert.Equal(55.0, policy.StepFor(1.0));
            Assert.Equal(55.0, policy.StepFor(SimulationClock.Day));
            Assert.Equal(248.0, policy.StepFor(SimulationClock.Year));
            Assert.Equal(248.0, policy.StepFor(1.0e9));
        }

        [Fact]
        public void TheStep_NeverShrinksWhenTheSpeedRises_AndStaysInsideItsRange()
        {
            var policy = new StepPolicy(55.0, 248.0);
            double previous = 0.0;
            for (double speed = 0.1; speed <= 1.0e8; speed *= 1.37)
            {
                double step = policy.StepFor(speed);
                Assert.True(step >= previous, "monotonic at " + speed);
                Assert.True(step >= 55.0 && step <= 248.0, "range at " + speed);
                previous = step;
            }
        }

        [Fact]
        public void BetweenTheLimits_TheStepGrowsGeometrically()
        {
            var policy = new StepPolicy(55.0, 248.0);
            double geometricMiddleSpeed = Math.Sqrt(SimulationClock.Day * SimulationClock.Year);

            Approx.Relative(Math.Sqrt(55.0 * 248.0), policy.StepFor(geometricMiddleSpeed), 1e-9, "step halfway in log-speed");
        }

        [Fact]
        public void TheStep_IsAPureFunctionOfTheSpeed()
        {
            var policy = new StepPolicy(55.0, 248.0);

            Assert.Equal(policy.StepFor(SimulationClock.Month), policy.StepFor(SimulationClock.Month));
        }

        [Fact]
        public void WithoutAHeadroom_TheStepIsConstant()
        {
            var policy = new StepPolicy(3600.0, 3600.0); // a system without moons

            Assert.Equal(3600.0, policy.StepFor(1.0));
            Assert.Equal(3600.0, policy.StepFor(SimulationClock.Month));
        }

        [Fact]
        public void InvalidArguments_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepPolicy(0.0, 10.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepPolicy(10.0, 5.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepPolicy(10.0, 20.0, 100.0, 50.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepPolicy(10.0, 20.0).StepFor(0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepPolicy(10.0, 20.0).StepFor(double.NaN); });
        }

        [Fact]
        public void TheControllersCeiling_IsInsideTheStepTheFactoryAccepts()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var controller = new SimulationController(system);

            double accepted = SolarSystemFactory.LongestAcceptedTimeStep(true);
            Assert.True(controller.StepPolicy.MaximumStep < accepted, "ceiling below the accepted limit");
            Assert.True(controller.StepPolicy.MaximumStep > controller.StepPolicy.BaseStep, "headroom exists");
            Approx.Relative(SolarSystemFactory.RecommendedMaxTimeStep(true), controller.StepPolicy.BaseStep, 1e-12, "base step is the factory's");
        }

        [Fact]
        public void ASystemWithoutMoons_KeepsItsStep()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false);
            var controller = new SimulationController(system);

            Assert.Equal(controller.StepPolicy.BaseStep, controller.StepPolicy.MaximumStep);
        }
    }

    public class StepBudgetTests
    {
        [Fact]
        public void TheLimit_IsThroughputTimesFrameTime()
        {
            var budget = new StepBudget(0.01, 300000.0);

            Assert.Equal(3000, budget.SubstepLimit);
        }

        [Fact]
        public void Measurements_MoveTheEstimateTowardTheMeasuredRate()
        {
            var budget = new StepBudget(0.01, 100000.0);

            for (int i = 0; i < 60; i++) budget.Record(4000, 0.01); // 400,000 steps per second
            Approx.Relative(400000.0, budget.EstimatedStepsPerSecond, 0.01, "estimate after many samples");
            Approx.Relative(4000.0, budget.SubstepLimit, 0.01, "limit");
        }

        [Fact]
        public void TinyOrInvalidMeasurements_AreIgnored()
        {
            var budget = new StepBudget(0.01, 100000.0);

            budget.Record(10, 0.00001);      // fewer than MinimumSample steps
            budget.Record(1000, 0.0);        // zero time
            budget.Record(1000, -1.0);       // negative time
            budget.Record(1000, double.NaN); // not a number
            Assert.Equal(100000.0, budget.EstimatedStepsPerSecond);
        }

        [Fact]
        public void TheLimit_StaysBetweenItsFloorAndCeiling()
        {
            var slow = new StepBudget(0.01, 1.0);
            Assert.Equal(StepBudget.MinimumLimit, slow.SubstepLimit);

            var fast = new StepBudget(0.01, 1.0e12);
            Assert.Equal(StepBudget.MaximumLimit, fast.SubstepLimit);
        }

        [Fact]
        public void InvalidArguments_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepBudget(0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new StepBudget(0.01, -5.0); });
        }
    }
}
