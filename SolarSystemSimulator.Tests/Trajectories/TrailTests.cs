using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using Xunit;

namespace SolarSystemSimulator.Tests.Trajectories
{
    public class TrailTests
    {
        private const double Day = 86400.0;

        [Fact]
        public void PhysicsWorld_ReportsEveryStep_WithTheTimeAtTheEndOfThatStep()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0, null, 100.0);
            var times = new List<double>();
            world.StepCompleted += t => times.Add(t);

            world.Advance(1000.0);

            Assert.Equal(10, times.Count);
            for (int i = 0; i < times.Count; i++) Approx.Absolute(100.0 * (i + 1), times[i], 1e-9, "step " + i);
            Assert.Equal(world.ElapsedSeconds, times[times.Count - 1]);

            world.Step(50.0);
            Assert.Equal(11, times.Count);
            Approx.Absolute(1050.0, times[10], 1e-9, "single step");
        }

        [Fact]
        public void TrailBuffer_KeepsTheNewestPoints_AndNeverGrowsPastItsCapacity()
        {
            var buffer = new TrailBuffer(4);
            for (int i = 0; i < 10; i++) buffer.Add(i, new Vector3d(i, 0.0, 0.0));

            Assert.Equal(4, buffer.Count);
            Assert.True(buffer.IsFull);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(6.0 + i, buffer.GetTime(i));
                Assert.Equal(6.0 + i, buffer.GetOffset(i).X);
            }

            buffer.Clear();
            Assert.Equal(0, buffer.Count);
            buffer.Add(99.0, Vector3d.UnitY);
            Assert.Equal(1, buffer.Count);
            Assert.Equal(Vector3d.UnitY, buffer.GetOffset(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => { buffer.GetOffset(1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { buffer.GetTime(-1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new TrailBuffer(1); });
        }

        [Fact]
        public void TheRecorder_HasOneTrailPerPlanetAndMoon_ButNoneForTheSun()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                Assert.Equal(8 + 18, recorder.Trails.Count);
                Assert.Null(recorder.GetTrail(system.Sun));
                Assert.Same(system.Sun, recorder.GetTrail(system.GetPlanet("Earth")).Parent);
                Assert.Same(system.GetPlanet("Earth"), recorder.GetTrail(system.GetMoon("Moon")).Parent);
                Assert.Throws<ArgumentNullException>(() => { recorder.GetTrail(null); });

                // Each trail starts with the body's starting position, and the intervals follow the periods.
                foreach (Trail trail in recorder.Trails)
                {
                    Assert.Equal(1, trail.Buffer.Count);
                    Approx.Relative(trail.ReferencePeriodSeconds * 1.1 / recorder.Capacity, trail.SampleInterval, 1e-12, trail.Body.Name + " interval");
                }
            }
        }

        [Fact]
        public void RecordedPoints_AreTheExactSimulatedPositions_AtTheTimesTheyWereTaken()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet earth = system.GetPlanet("Earth");
            Moon moon = system.GetMoon("Moon");
            var earthAt = new Dictionary<double, Vector3d>();
            var moonAt = new Dictionary<double, Vector3d>();
            system.World.StepCompleted += t =>
            {
                earthAt[t] = earth.Position - system.Sun.Position;
                moonAt[t] = moon.Position - earth.Position;
            };

            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(20.0 * Day);

                CheckAgainst(recorder.GetTrail(earth), earthAt);
                CheckAgainst(recorder.GetTrail(moon), moonAt);
            }
        }

        private static void CheckAgainst(Trail trail, Dictionary<double, Vector3d> actual)
        {
            Assert.True(trail.Buffer.Count > 5, trail.Body.Name + " recorded " + trail.Buffer.Count + " points");
            for (int i = 1; i < trail.Buffer.Count; i++) // point 0 is the starting state at time 0
            {
                double time = trail.Buffer.GetTime(i);
                Assert.True(actual.TryGetValue(time, out Vector3d expected), trail.Body.Name + ": no simulated state at t=" + time);
                Assert.Equal(expected, trail.Buffer.GetOffset(i));

                // Samples are taken on a fixed time grid, so an individual gap can differ from the interval by up to
                // one physics step (about 55 s here), but the grid itself never drifts.
                double gap = time - trail.Buffer.GetTime(i - 1);
                Assert.True(Math.Abs(gap - trail.SampleInterval) <= 120.0, trail.Body.Name + " sample gap " + gap);
            }

            double average = (trail.Buffer.GetTime(trail.Buffer.Count - 1) - trail.Buffer.GetTime(1)) / (trail.Buffer.Count - 2);
            Approx.Relative(trail.SampleInterval, average, 1e-3, trail.Body.Name + " average sample gap");
        }

        [Fact]
        public void TheHistory_IsBounded_AndHoldsAboutOneOrbit()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false, maxTimeStep: 3600.0);
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(150.0 * Day); // more than 1.1 Mercury years (97 days)

                Trail mercury = recorder.GetTrail(system.GetPlanet("Mercury"));
                Assert.Equal(recorder.Capacity, mercury.Buffer.Count);

                double span = mercury.Buffer.GetTime(mercury.Buffer.Count - 1) - mercury.Buffer.GetTime(0);
                Approx.Relative(1.1 * mercury.ReferencePeriodSeconds, span, 0.01, "time covered by Mercury's trail");
                Assert.True(mercury.Buffer.GetTime(0) > 0.0, "the starting point has been overwritten");

                Trail earth = recorder.GetTrail(system.GetPlanet("Earth"));
                Assert.True(earth.Buffer.Count < recorder.Capacity, "Earth's trail is still filling");
            }
        }

        [Fact]
        public void Clear_StartsAgainFromTheCurrentPositions()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(10.0 * Day);
                Trail earth = recorder.GetTrail(system.GetPlanet("Earth"));
                Assert.True(earth.Buffer.Count > 5);

                recorder.Clear();

                Assert.Equal(1, earth.Buffer.Count);
                Assert.Equal(system.GetPlanet("Earth").Position - system.Sun.Position, earth.Buffer.GetOffset(0));
                Approx.Absolute(10.0 * Day, earth.Buffer.GetTime(0), 100.0, "restart time");
                Assert.Equal(0, earth.Counter.Revolutions);
            }
        }

        [Fact]
        public void ResettingTheWorld_ClearsTheHistoryAutomatically()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(10.0 * Day);
                system.World.ResetToInitialState();
                system.World.Advance(1.0 * Day);

                Trail earth = recorder.GetTrail(system.GetPlanet("Earth"));
                Assert.True(earth.Buffer.Count < 6, "only the new day is recorded, not " + earth.Buffer.Count + " points");
                Assert.True(earth.Buffer.GetTime(earth.Buffer.Count - 1) <= 1.0 * Day + 1.0, "all points belong to the new run");
            }
        }

        [Fact]
        public void AfterDispose_NothingMoreIsRecorded()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var recorder = new TrailRecorder(system);
            system.World.Advance(5.0 * Day);
            int count = recorder.GetTrail(system.GetPlanet("Earth")).Buffer.Count;

            recorder.Dispose();
            system.World.Advance(5.0 * Day);

            Assert.Equal(count, recorder.GetTrail(system.GetPlanet("Earth")).Buffer.Count);
        }

        [Fact]
        public void MeasuredPeriods_AgreeWithThePublishedOnes_ForMoons()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(60.0 * Day);

                Trail io = recorder.GetTrail(system.GetMoon("Io"));
                Trail moon = recorder.GetTrail(system.GetMoon("Moon"));
                Assert.True(io.Counter.Revolutions >= 30, "Io revolutions " + io.Counter.Revolutions);
                Assert.Equal(2, moon.Counter.Revolutions);
                Approx.Relative(io.ReferencePeriodSeconds, io.Counter.MeasuredPeriod, 5e-3, "Io measured period");
                Approx.Relative(moon.ReferencePeriodSeconds, moon.Counter.MeasuredPeriod, 2e-2, "Moon measured period");
            }
        }

        [Fact]
        public void Arguments_AreValidated()
        {
            SolarSystem system = SolarSystemFactory.Create(includeMoons: false, maxTimeStep: 3600.0);

            Assert.Throws<ArgumentNullException>(() => { new TrailRecorder(null); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new TrailRecorder(system, 4); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new TrailRecorder(system, 100, 0.0); });
        }
    }
}
