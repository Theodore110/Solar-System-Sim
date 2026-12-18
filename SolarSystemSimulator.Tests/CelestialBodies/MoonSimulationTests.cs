using System;
using System.Collections.Generic;
using System.Diagnostics;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.CelestialBodies
{
    /// <summary>
    /// One simulated year of the complete system (Sun, 8 planets, 18 moons) at the default step, measured in a few ways.
    /// The run is done once and shared by the tests below. Nothing in the code moves a moon: periods, distances and the
    /// Earth's wobble all have to emerge from gravity.
    /// </summary>
    public class MoonSimulationTests
    {
        private const double Day = 86400.0;
        private const double Hour = 3600.0;

        private sealed class MoonTrack
        {
            public Moon Moon;
            public RevolutionCounter Counter;
            public double MinDistance = double.MaxValue;
            public double MaxDistance;
        }

        private sealed class YearRun
        {
            public SolarSystem System;
            public readonly Dictionary<string, MoonTrack> Tracks = new Dictionary<string, MoonTrack>();
            public double EarthWobbleMin = double.MaxValue;
            public double EarthWobbleMax;
            public double MaxEnergyDrift;
            public double MaxAngularMomentumDrift;
            public double MomentumDrift;
            public double WallSeconds;
        }

        private static readonly Lazy<YearRun> Year = new Lazy<YearRun>(RunOneYear);

        private static YearRun RunOneYear()
        {
            var run = new YearRun { System = SolarSystemFactory.Create() };
            SolarSystem system = run.System;
            var earthMoon = new List<CelestialBody> { system.GetPlanet("Earth"), system.GetMoon("Moon") };

            foreach (Moon moon in system.Moons)
            {
                Vector3d relPos = moon.Position - moon.Parent.Position;
                Vector3d relVel = moon.Velocity - moon.Parent.Velocity;
                var counter = RevolutionCounter.FromState(relPos, relVel);
                counter.Start(0.0, relPos);
                run.Tracks.Add(moon.Name, new MoonTrack { Moon = moon, Counter = counter });
            }

            var monitor = new ConservationMonitor(system.World.Solver);
            monitor.Reset(system.World.Bodies);

            var watch = Stopwatch.StartNew();
            int hours = (int)Math.Round(365.25 * 24.0);
            for (int hour = 1; hour <= hours; hour++)
            {
                system.World.Advance(Hour);
                foreach (MoonTrack track in run.Tracks.Values)
                {
                    Vector3d relPos = track.Moon.Position - track.Moon.Parent.Position;
                    track.Counter.Update(system.World.ElapsedSeconds, relPos);
                    double d = relPos.Length;
                    track.MinDistance = Math.Min(track.MinDistance, d);
                    track.MaxDistance = Math.Max(track.MaxDistance, d);
                }

                double wobble = (system.GetPlanet("Earth").Position - SystemMeasurements.CenterOfMass(earthMoon)).Length;
                run.EarthWobbleMin = Math.Min(run.EarthWobbleMin, wobble);
                run.EarthWobbleMax = Math.Max(run.EarthWobbleMax, wobble);

                if (hour % 24 == 0) monitor.Update(system.World.Bodies);
            }

            watch.Stop();
            run.WallSeconds = watch.Elapsed.TotalSeconds;
            run.MaxEnergyDrift = monitor.MaxAbsEnergyDrift;
            run.MaxAngularMomentumDrift = monitor.MaxAbsAngularMomentumDrift;
            run.MomentumDrift = monitor.MomentumDrift;

            Console.WriteLine("One simulated year with {0} bodies took {1:F1} s of computing at a {2:F1} s step.",
                system.World.Bodies.Count, run.WallSeconds, system.World.MaxTimeStep);
            return run;
        }

        [Fact]
        public void EveryMoonsSimulatedPeriod_MatchesItsPublishedSiderealPeriod()
        {
            // 0.5% for every moon except ours. The Moon is the one moon strongly disturbed by the Sun: the Sun pulls on it
            // about twice as hard as the Earth does (most of that pull is shared with the Earth, but the difference, the
            // solar tide, is large). The tabulated numbers are MEAN elements, and starting a perturbed orbit from them as
            // if they were osculating (instantaneous) ones gives a mean period about 1% off. That is an honest result of
            // the physics, so the Moon gets 1.5%.
            YearRun run = Year.Value;
            var failures = new List<string>();

            foreach (MoonTrack track in run.Tracks.Values)
            {
                MoonData data = run.System.GetMoonData(track.Moon);
                double measuredDays = track.Counter.MeasuredPeriod / Day;
                double error = (measuredDays - data.SiderealOrbitalPeriodDays) / data.SiderealOrbitalPeriodDays;
                double allowed = track.Moon.Name == "Moon" ? 1.5e-2 : 5e-3;
                Console.WriteLine("{0,-10} reference {1,10:F4} d  simulated {2,10:F4} d  error {3,9:P3}  ({4} revolutions)",
                    track.Moon.Name, data.SiderealOrbitalPeriodDays, measuredDays, error, track.Counter.Revolutions);

                if (track.Counter.Revolutions < 1) failures.Add(track.Moon.Name + " completed no revolution in a year");
                else if (Math.Abs(error) > allowed) failures.Add(track.Moon.Name + " period error " + error.ToString("P3") + " (allowed " + allowed.ToString("P1") + ")");
            }

            Assert.True(failures.Count == 0, string.Join("; ", failures));
        }

        [Fact]
        public void TheGalileanMoons_ObeyKeplersThirdLaw_WithOneCommonConstant()
        {
            // T^2 / a^3 must be the same for Io, Europa, Ganymede and Callisto (it is 4 pi^2 / G M_Jupiter),
            // using only the distances put in and the periods measured from the simulation.
            YearRun run = Year.Value;
            var ratios = new List<double>();

            foreach (string name in new[] { "Io", "Europa", "Ganymede", "Callisto" })
            {
                MoonTrack track = run.Tracks[name];
                double a = run.System.GetMoonData(track.Moon).Orbit.SemiMajorAxisMetres;
                double t = track.Counter.MeasuredPeriod;
                ratios.Add(t * t / (a * a * a));
            }

            for (int i = 1; i < ratios.Count; i++) Approx.Relative(ratios[0], ratios[i], 1e-2, "T^2/a^3 of moon " + i + " against Io");

            double jupiterMu = PhysicsConstants.GravitationalConstant * run.System.GetPlanet("Jupiter").Mass;
            Approx.Relative(4.0 * Math.PI * Math.PI / jupiterMu, ratios[0], 1e-2, "T^2/a^3 against 4 pi^2 / (G M_Jupiter)");
        }

        [Fact]
        public void EveryMoonStaysBoundToItsPlanet_ForAYear()
        {
            YearRun run = Year.Value;

            foreach (MoonTrack track in run.Tracks.Values)
            {
                MoonOrbitData orbit = run.System.GetMoonData(track.Moon).Orbit;
                double a = orbit.SemiMajorAxisMetres;
                double e = orbit.Eccentricity;

                Assert.True(track.MinDistance > a * (1.0 - e) * 0.9, track.Moon.Name + " came as close as " + (track.MinDistance / 1000.0).ToString("F0") + " km");
                Assert.True(track.MaxDistance < a * (1.0 + e) * 1.1, track.Moon.Name + " went as far as " + (track.MaxDistance / 1000.0).ToString("F0") + " km");
            }
        }

        [Fact]
        public void TheMoon_SwingsBetweenItsPerigeeAndApogee()
        {
            MoonTrack moon = Year.Value.Tracks["Moon"];

            Assert.True(moon.MinDistance < 3.75e8 && moon.MaxDistance > 3.95e8,
                "Moon distance range " + (moon.MinDistance / 1000.0).ToString("F0") + ".." + (moon.MaxDistance / 1000.0).ToString("F0") + " km");
        }

        [Fact]
        public void TheEarth_WobblesAroundTheEarthMoonBarycentre_ByAboutFourThousandSevenHundredKilometres()
        {
            YearRun run = Year.Value;

            Console.WriteLine("Earth-barycentre distance over a year: {0:F0} .. {1:F0} km", run.EarthWobbleMin / 1000.0, run.EarthWobbleMax / 1000.0);
            Assert.True(run.EarthWobbleMin > 4.3e6 && run.EarthWobbleMax < 5.1e6,
                "Earth wobble " + run.EarthWobbleMin.ToString("E3") + " .. " + run.EarthWobbleMax.ToString("E3") + " m");
            Assert.True(run.EarthWobbleMax - run.EarthWobbleMin > 2e5, "the wobble changes as the Moon's distance changes");
        }

        [Fact]
        public void ConservedQuantities_StayConstant_WithAllMoonsIncluded()
        {
            YearRun run = Year.Value;

            Console.WriteLine("One-year drift with moons: energy {0:E2}, angular momentum {1:E2}, momentum {2:E2}",
                run.MaxEnergyDrift, run.MaxAngularMomentumDrift, run.MomentumDrift);
            Assert.True(run.MaxEnergyDrift < 1e-7, "energy drift " + run.MaxEnergyDrift.ToString("E2"));
            Assert.True(run.MaxAngularMomentumDrift < 1e-10, "angular momentum drift " + run.MaxAngularMomentumDrift.ToString("E2"));
            Assert.True(run.MomentumDrift < 1e-12, "momentum drift " + run.MomentumDrift.ToString("E2"));
        }

        [Fact]
        public void ThePlanetsRemainOnTheirOrbits_WithMoonsAttached()
        {
            SolarSystem system = Year.Value.System;

            foreach (Planet planet in system.Planets)
            {
                Assert.True(planet.Position.Length < 6e12, planet.Name + " is still in the solar system");
                OrbitalElements elements = OrbitalMechanics.ComputeElements(planet, system.Sun);
                double publishedA = system.GetReferenceData(planet).Orbit.SemiMajorAxisMetres;
                Approx.Relative(publishedA, elements.SemiMajorAxis, 1e-2, planet.Name + " semi-major axis after a year");
            }
        }

        [Fact]
        public void ResetAndReplay_GivesTheSameMoonPositions_Exactly()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Moon titan = system.GetMoon("Titan");
            Vector3d start = titan.Position;

            system.World.Advance(5.0 * Day);
            Vector3d firstRun = titan.Position;
            Assert.True((firstRun - start).Length > 1e8, "Titan moved");
            system.World.ResetToInitialState();

            Assert.Equal(start, titan.Position);
            system.World.Advance(5.0 * Day);
            Assert.Equal(firstRun, titan.Position);
        }
    }
}
