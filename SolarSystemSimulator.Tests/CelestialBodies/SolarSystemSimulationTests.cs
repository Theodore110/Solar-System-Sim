using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.CelestialBodies
{
    /// <summary>
    /// Time-stepped tests of the whole solar system. The real system is a perturbed N-body system, so
    /// perfect Kepler orbits are NOT expected here: periods and distances should agree with the published
    /// values to a fraction of a percent, and conserved quantities should stay constant.
    /// The long runs take a few seconds in a Release build.
    /// </summary>
    public class SolarSystemSimulationTests
    {
        private const double AU = PhysicsConstants.AstronomicalUnit;
        private const double Day = 86400.0;
        private const double JulianYear = 365.25 * Day;

        /// <summary>Follows how far a planet has swept around the Sun and times each completed full revolution.</summary>
        private sealed class RevolutionTimer
        {
            private readonly Planet _planet;
            private readonly Star _sun;
            private double _previousAngle;
            private double _swept;
            private double _nextTarget = 2.0 * Math.PI;
            private double _lastCrossing;

            public RevolutionTimer(Planet planet, Star sun)
            {
                _planet = planet;
                _sun = sun;
                _previousAngle = CurrentAngle();
            }

            public int Revolutions { get; private set; }

            /// <summary>Sidereal period in seconds: time of the last completed revolution divided by how many were completed.</summary>
            public double Period => Revolutions > 0 ? _lastCrossing / Revolutions : double.NaN;

            public void Update(double timeBefore, double interval)
            {
                double angle = CurrentAngle();
                double delta = angle - _previousAngle;
                if (delta > Math.PI) delta -= 2.0 * Math.PI;
                else if (delta <= -Math.PI) delta += 2.0 * Math.PI;
                _previousAngle = angle;

                double sweptBefore = _swept;
                _swept += delta;
                while (delta > 0.0 && _swept >= _nextTarget)
                {
                    double fraction = (_nextTarget - sweptBefore) / delta;
                    _lastCrossing = timeBefore + fraction * interval;
                    Revolutions++;
                    _nextTarget += 2.0 * Math.PI;
                }
            }

            private double CurrentAngle()
            {
                Vector3d offset = _planet.Position - _sun.Position;
                return Math.Atan2(-offset.Z, offset.X);
            }
        }

        [Fact]
        public void SimulatedYears_MatchThePublishedSiderealPeriods_ForAllEightPlanets()
        {
            SolarSystem system = SolarSystemFactory.Create(maxTimeStep: 7200.0, includeMoons: false);
            var timers = new RevolutionTimer[system.Planets.Count];
            for (int i = 0; i < timers.Length; i++) timers[i] = new RevolutionTimer(system.Planets[i], system.Sun);

            // 168 years: long enough for Neptune (164.8 years) to complete one full revolution.
            double chunk = 0.5 * Day;
            int chunks = (int)Math.Round(168.0 * JulianYear / chunk);
            for (int step = 0; step < chunks; step++)
            {
                double before = system.World.ElapsedSeconds;
                system.World.Advance(chunk);
                for (int i = 0; i < timers.Length; i++) timers[i].Update(before, chunk);
            }

            for (int i = 0; i < timers.Length; i++)
            {
                Planet planet = system.Planets[i];
                double referenceDays = system.GetReferenceData(planet).SiderealOrbitalPeriodDays;
                Assert.True(timers[i].Revolutions >= 1, planet.Name + " completed no full revolution");
                double measuredDays = timers[i].Period / Day;
                Console.WriteLine("{0,-8} reference {1,12:F3} d  simulated {2,12:F3} d  error {3,9:P4}  ({4} revolutions)",
                    planet.Name, referenceDays, measuredDays, (measuredDays - referenceDays) / referenceDays, timers[i].Revolutions);
                Approx.Relative(referenceDays, measuredDays, 3e-3, planet.Name + " sidereal period (days)");
            }
        }

        [Fact]
        public void OrbitShapes_EmergeFromTheSimulation_PerihelionAndAphelionAreReached()
        {
            // Mercury (e = 0.206) and Mars (e = 0.093) must swing between the distances the published
            // eccentricities predict, although nothing in the code draws an ellipse.
            SolarSystem system = SolarSystemFactory.Create(maxTimeStep: 3600.0, includeMoons: false);
            Planet mercury = system.GetPlanet("Mercury");
            Planet mars = system.GetPlanet("Mars");
            double mercuryMin = double.MaxValue, mercuryMax = 0.0, marsMin = double.MaxValue, marsMax = 0.0;

            for (int i = 0; i < 5 * 365 * 4; i++) // five years in six-hour samples
            {
                system.World.Advance(0.25 * Day);
                double dm = mercury.DistanceTo(system.Sun);
                double dr = mars.DistanceTo(system.Sun);
                mercuryMin = Math.Min(mercuryMin, dm);
                mercuryMax = Math.Max(mercuryMax, dm);
                marsMin = Math.Min(marsMin, dr);
                marsMax = Math.Max(marsMax, dr);
            }

            OrbitData mercuryOrbit = system.GetReferenceData(mercury).Orbit;
            OrbitData marsOrbit = system.GetReferenceData(mars).Orbit;
            Approx.Relative(mercuryOrbit.PerihelionMetres, mercuryMin, 0.01, "Mercury closest approach");
            Approx.Relative(mercuryOrbit.AphelionMetres, mercuryMax, 0.01, "Mercury farthest distance");
            Approx.Relative(marsOrbit.PerihelionMetres, marsMin, 0.01, "Mars closest approach");
            Approx.Relative(marsOrbit.AphelionMetres, marsMax, 0.01, "Mars farthest distance");
        }

        [Fact]
        public void EnergyMomentumAndAngularMomentum_AreConserved_OverTwentyYears()
        {
            SolarSystem system = SolarSystemFactory.Create(maxTimeStep: 3600.0, includeMoons: false);
            var monitor = new ConservationMonitor(system.World.Solver);
            monitor.Reset(system.World.Bodies);

            for (int month = 0; month < 240; month++)
            {
                system.World.Advance(30.4375 * Day);
                monitor.Update(system.World.Bodies);
            }

            Console.WriteLine("20-year drift: energy {0:E2}, angular momentum {1:E2}, momentum {2:E2}",
                monitor.MaxAbsEnergyDrift, monitor.MaxAbsAngularMomentumDrift, monitor.MomentumDrift);
            Assert.True(monitor.MaxAbsEnergyDrift < 1e-7, "energy drift " + monitor.MaxAbsEnergyDrift.ToString("E2"));
            Assert.True(monitor.MaxAbsAngularMomentumDrift < 1e-10, "angular momentum drift " + monitor.MaxAbsAngularMomentumDrift.ToString("E2"));
            Assert.True(monitor.MomentumDrift < 1e-12, "momentum drift " + monitor.MomentumDrift.ToString("E2"));
        }

        [Fact]
        public void TheSun_WobblesAroundTheBarycentre_ByAboutOneSolarRadius()
        {
            // Jupiter alone shifts the Sun's centre 7.4e8 m (1.07 solar radii) from the barycentre, and
            // Saturn adds up to 4.1e8 m when they line up. This emerges purely from planet-on-Sun gravity.
            SolarSystem system = SolarSystemFactory.Create(maxTimeStep: 7200.0, includeMoons: false);
            double largest = 0.0;

            for (int month = 0; month < 60 * 12; month++)
            {
                system.World.Advance(30.4375 * Day);
                largest = Math.Max(largest, system.Sun.Position.Length);
            }

            Console.WriteLine("Largest Sun-barycentre distance in 60 years: {0:E3} m = {1:F2} solar radii", largest, largest / system.Sun.Radius);
            Assert.True(largest > 8e8 && largest < 1.7e9, "largest Sun-barycentre distance " + largest.ToString("E3") + " m");
        }

        [Fact]
        public void Earth_StaysOnItsOrbit_ForAHundredYears()
        {
            // Planet-planet perturbations must not wreck the orbit: Earth stays between about 0.98 and 1.02 AU.
            SolarSystem system = SolarSystemFactory.Create(maxTimeStep: 7200.0, includeMoons: false);
            Planet earth = system.GetPlanet("Earth");
            double min = double.MaxValue, max = 0.0;

            for (int day = 0; day < 100 * 365; day += 5)
            {
                system.World.Advance(5.0 * Day);
                double d = earth.DistanceTo(system.Sun);
                min = Math.Min(min, d);
                max = Math.Max(max, d);
            }

            Console.WriteLine("Earth-Sun distance over 100 years: {0:F5} .. {1:F5} AU", min / AU, max / AU);
            Assert.True(min > 0.975 * AU && max < 1.025 * AU, "Earth distance range " + (min / AU).ToString("F4") + ".." + (max / AU).ToString("F4") + " AU");
        }
    }
}
