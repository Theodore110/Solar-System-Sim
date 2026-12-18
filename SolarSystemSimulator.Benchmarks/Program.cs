using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Simulation;

namespace SolarSystemSimulator.Benchmarks
{
    /// <summary>
    /// Measures what the physics costs, so the figures in docs/Performance.md can be reproduced on any computer.
    /// Each measurement runs a warm-up first (so the JIT compiler is not being timed) and then repeats until at least
    /// <see cref="MinimumMeasuringSeconds"/> have passed, so one slow moment does not decide the result.
    /// </summary>
    internal static class Program
    {
        private const double MinimumMeasuringSeconds = 1.0;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static int Main(string[] args)
        {
            if (!IsOptimised())
            {
                Console.WriteLine("WARNING: this is a Debug build. Timings are meaningless; run with -c Release.");
                Console.WriteLine();
            }

            Console.WriteLine("Solar System Simulator - physics benchmarks");
            Console.WriteLine("Runtime " + Environment.Version + ", " + Environment.ProcessorCount + " logical processors, "
                              + (Stopwatch.IsHighResolution ? "high-resolution" : "low-resolution") + " timer");
            Console.WriteLine();

            RealSystemSection();
            ScalingSection();
            InteractionSection();
            AllocationSection();
            return 0;
        }

        // ---------------------------------------------------------------------------------------------------------
        // 1. The real system: how many integration steps per second, and what simulation speed that allows.
        // ---------------------------------------------------------------------------------------------------------
        private static void RealSystemSection()
        {
            Console.WriteLine("1. THE SOLAR SYSTEM AS SHIPPED (Velocity Verlet, all pairs interact)");

            SolarSystem system = SolarSystemFactory.Create();
            PhysicsWorld world = system.World;
            world.MaxSubstepsPerAdvance = int.MaxValue / 2;
            double stepsPerSecond = MeasureStepsPerSecond(world);
            int n = world.Bodies.Count;
            Console.WriteLine("   27 bodies (Sun, 8 planets, 18 moons), " + (n * (n - 1) / 2) + " pairs: "
                              + stepsPerSecond.ToString("N0", Inv) + " integration steps per second ("
                              + (1.0e9 / stepsPerSecond).ToString("0", Inv) + " ns per step)");

            SolarSystem planetsOnly = SolarSystemFactory.Create(null, true, null, null, false);
            planetsOnly.World.MaxSubstepsPerAdvance = int.MaxValue / 2;
            double planetSteps = MeasureStepsPerSecond(planetsOnly.World);
            int p = planetsOnly.World.Bodies.Count;
            Console.WriteLine("    9 bodies (Sun, 8 planets), " + (p * (p - 1) / 2) + " pairs: "
                              + planetSteps.ToString("N0", Inv) + " integration steps per second");
            Console.WriteLine();

            // The step the controller really uses at each speed preset (see StepPolicy), and what that costs per 60 Hz frame.
            var controller = new SimulationController(SolarSystemFactory.Create());
            Console.WriteLine("   Speed preset   step used (s)   steps per frame   CPU time per frame   share of a 16.7 ms frame");
            for (int i = 0; i < SimulationClock.SpeedLadder.Length; i++)
            {
                double speed = SimulationClock.SpeedLadder[i];
                double step = controller.StepPolicy.StepFor(speed);
                double stepsPerFrame = speed / 60.0 / step;
                double ms = stepsPerFrame / stepsPerSecond * 1000.0;
                Console.WriteLine("   " + Pad(SimulationClock.PresetNames[i] + "/s", 15) + Pad(step.ToString("0.0", Inv), 16)
                                  + Pad(stepsPerFrame.ToString("N1", Inv), 18) + Pad(ms.ToString("0.000", Inv) + " ms", 21)
                                  + (ms / (1000.0 / 60.0) * 100.0).ToString("0.0", Inv) + " %");
            }

            controller.Dispose();
            Console.WriteLine();
        }

        // ---------------------------------------------------------------------------------------------------------
        // 2. Scaling: time for ONE gravity evaluation against the number of bodies. Direct summation is O(n^2), so doubling
        //    the bodies should roughly quadruple the time.
        // ---------------------------------------------------------------------------------------------------------
        private static void ScalingSection()
        {
            Console.WriteLine("2. SCALING OF ONE GRAVITY EVALUATION (synthetic bodies on circular orbits)");
            Console.WriteLine("   " + Pad("bodies", 9) + Pad("pairs", 10) + Pad("time / evaluation", 20)
                              + Pad("ns / pair", 12) + "time vs previous row");

            double previous = 0.0;
            foreach (int n in new[] { 10, 27, 50, 100, 200, 400, 800, 1600 })
            {
                PhysicsWorld world = BuildSyntheticWorld(n);
                double seconds = MeasureSecondsPerCall(() => world.Solver.ComputeAccelerations(world.Bodies));
                long pairs = (long)n * (n - 1) / 2;
                string ratio = previous > 0.0 ? (seconds / previous).ToString("0.00", Inv) + "x" : "";
                Console.WriteLine("   " + Pad(n.ToString(Inv), 9) + Pad(pairs.ToString("N0", Inv), 10)
                                  + Pad(FormatTime(seconds), 20) + Pad((seconds / pairs * 1e9).ToString("0.00", Inv), 12) + ratio);
                previous = seconds;
            }

            Console.WriteLine();
        }

        // ---------------------------------------------------------------------------------------------------------
        // 3. What it costs to include every gravitational interaction, compared with leaving some out.
        // ---------------------------------------------------------------------------------------------------------
        private static void InteractionSection()
        {
            Console.WriteLine("3. COST OF INCLUDING EVERY GRAVITATIONAL INTERACTION (27 bodies, one gravity evaluation)");
            Console.WriteLine("   " + Pad("what is included", 56) + Pad("pair terms", 12) + Pad("time", 14) + "relative");

            SolarSystem full = SolarSystemFactory.Create();
            double fullTime = MeasureSecondsPerCall(() => full.World.Solver.ComputeAccelerations(full.World.Bodies));
            int n = full.World.Bodies.Count;
            long allPairs = (long)n * (n - 1) / 2;
            Row("every body pulls every other body (shipped)", allPairs * 2, fullTime, fullTime);

            // Moons and planets do not pull on each other's neighbours: only the Sun pulls. The loop still visits every pair,
            // but half of the force terms are skipped. Shown to prove that switching bodies' gravity off saves little with direct summation.
            SolarSystem sunOnly = SolarSystemFactory.Create();
            foreach (CelestialBody body in sunOnly.World.Bodies)
            {
                if (body.Type != BodyType.Star) body.ExertsGravity = false;
            }

            double sunOnlyTime = MeasureSecondsPerCall(() => sunOnly.World.Solver.ComputeAccelerations(sunOnly.World.Bodies));
            Row("only the Sun pulls (ExertsGravity=false on the rest)", n - 1, sunOnlyTime, fullTime);

            SolarSystem noMoons = SolarSystemFactory.Create(null, true, null, null, false);
            double noMoonsTime = MeasureSecondsPerCall(() => noMoons.World.Solver.ComputeAccelerations(noMoons.World.Bodies));
            int p = noMoons.World.Bodies.Count;
            Row("Sun and planets only (no moons in the world)", (long)p * (p - 1), noMoonsTime, fullTime);

            Console.WriteLine();
            Console.WriteLine("   The larger cost of moons is the time step, not the force count: with moons the step must shrink to resolve Phobos'");
            Console.WriteLine("   7.7 h orbit (see section 1), so one simulated year needs many more steps.");
            Console.WriteLine();
        }

        private static void Row(string text, long terms, double seconds, double reference)
        {
            Console.WriteLine("   " + Pad(text, 56) + Pad(terms.ToString("N0", Inv), 12) + Pad(FormatTime(seconds), 14)
                              + (seconds / reference).ToString("0.00", Inv) + "x");
        }

        // ---------------------------------------------------------------------------------------------------------
        // 4. Memory: bytes allocated by the simulation loop. Zero means the garbage collector never has work to do.
        // ---------------------------------------------------------------------------------------------------------
        private static void AllocationSection()
        {
            Console.WriteLine("4. ALLOCATIONS IN THE SIMULATION LOOP (bytes on the managed heap)");

            SolarSystem system = SolarSystemFactory.Create();
            PhysicsWorld world = system.World;
            world.Advance(10 * world.MaxTimeStep); // warm-up

            const int steps = 100000;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steps; i++) world.Step(world.MaxTimeStep);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Console.WriteLine("   " + steps.ToString("N0", Inv) + " integration steps: " + bytes + " bytes allocated ("
                              + ((double)bytes / steps).ToString("0.000", Inv) + " bytes per step)");

            int gen0Before = GC.CollectionCount(0);
            for (int i = 0; i < steps; i++) world.Step(world.MaxTimeStep);
            Console.WriteLine("   garbage collections during another " + steps.ToString("N0", Inv) + " steps: "
                              + (GC.CollectionCount(0) - gen0Before));
            Console.WriteLine();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>A star plus (n-1) planets spread over a range of radii, each on a circular orbit, for scaling tests.</summary>
        private static PhysicsWorld BuildSyntheticWorld(int n)
        {
            var world = new PhysicsWorld { MaxTimeStep = 3600.0 };
            var star = new Star("Star", 1.98847e30, 6.957e8, BodyColor.White);
            world.AddBody(star);
            double mu = PhysicsConstants.GravitationalConstant * star.Mass;
            for (int i = 1; i < n; i++)
            {
                double radius = PhysicsConstants.AstronomicalUnit * (0.3 + 30.0 * i / n);
                double speed = Math.Sqrt(mu / radius);
                double angle = i * 2.399963229728653; // golden angle: spreads the bodies around the orbit
                var planet = new Planet("P" + i.ToString(Inv), 1.0e23, 1.0e6, BodyColor.White, star)
                {
                    Position = new Vector3d(radius * Math.Cos(angle), 0.0, radius * Math.Sin(angle)),
                    Velocity = new Vector3d(-speed * Math.Sin(angle), 0.0, speed * Math.Cos(angle))
                };
                world.AddBody(planet);
            }

            return world;
        }

        private static double MeasureStepsPerSecond(PhysicsWorld world)
        {
            double step = world.MaxTimeStep;
            const int batch = 2000;
            world.Advance(batch * step); // warm-up
            long steps = 0;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < MinimumMeasuringSeconds)
            {
                world.Advance(batch * step);
                steps += batch;
            }

            return steps / watch.Elapsed.TotalSeconds;
        }

        private static double MeasureSecondsPerCall(Action action)
        {
            for (int i = 0; i < 200; i++) action(); // warm-up

            // Find a batch size that takes about 50 ms, then repeat batches until the measuring time is used up.
            int batch = 1;
            var watch = Stopwatch.StartNew();
            while (true)
            {
                watch.Restart();
                for (int i = 0; i < batch; i++) action();
                if (watch.Elapsed.TotalSeconds > 0.05 || batch > (1 << 26)) break;
                batch *= 2;
            }

            long calls = 0;
            watch.Restart();
            while (watch.Elapsed.TotalSeconds < MinimumMeasuringSeconds)
            {
                for (int i = 0; i < batch; i++) action();
                calls += batch;
            }

            return watch.Elapsed.TotalSeconds / calls;
        }

        private static string FormatTime(double seconds)
        {
            if (seconds < 1e-6) return (seconds * 1e9).ToString("0.0", Inv) + " ns";
            if (seconds < 1e-3) return (seconds * 1e6).ToString("0.00", Inv) + " us";
            return (seconds * 1e3).ToString("0.00", Inv) + " ms";
        }

        private static string Pad(string text, int width)
        {
            return text.Length >= width ? text + " " : text.PadRight(width);
        }

        private static bool IsOptimised()
        {
#if DEBUG
            return false;
#else
            return true;
#endif
        }
    }
}
