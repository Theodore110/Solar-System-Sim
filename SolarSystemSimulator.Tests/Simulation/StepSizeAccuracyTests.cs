using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Simulation;
using Xunit;

namespace SolarSystemSimulator.Tests.Simulation
{
    /// <summary>
    /// The fast speeds use a longer integration step (see StepPolicy). These tests measure what that costs by running the
    /// full system for two years with the fine step and with the longest step the policy would ever use, and comparing.
    /// </summary>
    public class StepSizeAccuracyTests
    {
        private static SolarSystem Run(double step, double years)
        {
            SolarSystem system = SolarSystemFactory.Create();
            system.World.MaxTimeStep = step;
            double target = years * SimulationClock.Year;
            double chunk = 10.0 * 86400.0; // chunks keep every Advance call below the physics world's per-call substep cap
            while (system.World.ElapsedSeconds < target - 1.0)
            {
                double advanced = system.World.Advance(Math.Min(chunk, target - system.World.ElapsedSeconds));
                Assert.True(advanced > 0.0, "the run makes progress");
            }

            return system;
        }

        [Fact]
        public void TheLongestPolicyStep_GivesTheSamePlanetsAndMoonAsTheFineStep_OverTwoYears()
        {
            var policy = new SimulationController(SolarSystemFactory.Create()).StepPolicy;
            SolarSystem fine = Run(policy.BaseStep, 2.0);
            SolarSystem coarse = Run(policy.MaximumStep, 2.0);

            Approx.Absolute(fine.World.ElapsedSeconds, coarse.World.ElapsedSeconds, 1.0, "both runs cover the same time");

            foreach (Planet planet in fine.Planets)
            {
                Planet other = coarse.GetPlanet(planet.Name);
                double orbitRadius = (planet.Position - fine.Sun.Position).Length;
                double error = Vector3d.Distance(planet.Position, other.Position) / orbitRadius;
                Assert.True(error < 1.0e-5, planet.Name + " differs by " + error.ToString("E2") + " of its orbit radius");
            }

            // The Moon, the fastest sizeable moon: compare its direction as seen from Earth.
            Vector3d fineMoon = fine.GetMoon("Moon").Position - fine.GetPlanet("Earth").Position;
            Vector3d coarseMoon = coarse.GetMoon("Moon").Position - coarse.GetPlanet("Earth").Position;
            double cosine = Vector3d.Dot(fineMoon, coarseMoon) / (fineMoon.Length * coarseMoon.Length);
            double degrees = Math.Acos(Math.Min(1.0, cosine)) * 180.0 / Math.PI;
            Assert.True(degrees < 1.0, "the Moon's direction differs by " + degrees.ToString("F3") + " degrees");
        }

        [Fact]
        public void TheLongestPolicyStep_ConservesEnergyOverTwoYears()
        {
            var policy = new SimulationController(SolarSystemFactory.Create()).StepPolicy;
            SolarSystem system = SolarSystemFactory.Create();
            system.World.MaxTimeStep = policy.MaximumStep;
            var monitor = new ConservationMonitor(system.World.Solver);
            monitor.Reset(system.World.Bodies);

            double target = 2.0 * SimulationClock.Year;
            while (system.World.ElapsedSeconds < target - 1.0)
            {
                system.World.Advance(10.0 * 86400.0);
                monitor.Update(system.World.Bodies);
            }

            Assert.True(monitor.MaxAbsEnergyDrift < 1.0e-9, "energy drift " + monitor.MaxAbsEnergyDrift.ToString("E2"));
            Assert.True(monitor.MaxAbsAngularMomentumDrift < 1.0e-9, "angular momentum drift " + monitor.MaxAbsAngularMomentumDrift.ToString("E2"));
        }
    }
}
