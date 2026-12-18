using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Trajectories
{
    /// <summary>The recorded path of one planet or moon, plus its running revolution counter.</summary>
    public sealed class Trail
    {
        internal Trail(CelestialBody body, CelestialBody parent, double referencePeriodSeconds, double sampleInterval, int capacity)
        {
            Body = body;
            Parent = parent;
            ReferencePeriodSeconds = referencePeriodSeconds;
            SampleInterval = sampleInterval;
            Buffer = new TrailBuffer(capacity);
        }

        public CelestialBody Body { get; }

        /// <summary>The Sun for a planet, the planet for a moon. Trail points are offsets from this body.</summary>
        public CelestialBody Parent { get; }

        /// <summary>The published sidereal period, used as the reference value for comparisons (seconds).</summary>
        public double ReferencePeriodSeconds { get; }

        /// <summary>Simulated seconds between recorded points.</summary>
        public double SampleInterval { get; }

        public TrailBuffer Buffer { get; }

        /// <summary>Counts completed revolutions and measures the period from the simulated motion.</summary>
        public RevolutionCounter Counter { get; internal set; }

        internal double NextSampleTime;
    }

    /// <summary>
    /// Records the path of every planet and moon while the simulation runs, from the ACTUAL simulated positions, one
    /// point every <c>(published period x 1.1) / capacity</c> simulated seconds, so a full buffer holds about 1.1 orbits
    /// of every body whatever its period: Mercury's trail spans 97 days and Neptune's 181 years. Because the interval
    /// is measured in simulated time, trails look the same at any simulation speed, and pausing records nothing.
    ///
    /// It listens to <see cref="PhysicsWorld.StepCompleted"/>, so points are taken at the exact simulated times even when
    /// one frame advances many days. The same samples feed one <see cref="RevolutionCounter"/> per body, which measures
    /// the period of the simulated orbit for comparison with the published value.
    ///
    /// Memory is bounded: capacity points per body (default 720), allocated once.
    /// </summary>
    public sealed class TrailRecorder : IDisposable
    {
        private const double SecondsPerDay = 86400.0;

        private readonly SolarSystem _system;
        private readonly List<Trail> _trails = new List<Trail>();
        private readonly Dictionary<CelestialBody, Trail> _byBody = new Dictionary<CelestialBody, Trail>();
        private double _lastTime;

        public TrailRecorder(SolarSystem system, int capacity = 720, double orbitsKept = 1.1)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
            if (capacity < 8) throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Use at least 8 points per trail.");
            if (!(orbitsKept > 0.0) || double.IsInfinity(orbitsKept)) throw new ArgumentOutOfRangeException(nameof(orbitsKept), orbitsKept, "The number of orbits kept must be positive.");

            Capacity = capacity;
            foreach (Planet planet in system.Planets)
            {
                double period = system.GetReferenceData(planet).SiderealOrbitalPeriodDays * SecondsPerDay;
                Add(planet, planet.Parent, period, orbitsKept);
            }

            foreach (Moon moon in system.Moons)
            {
                Add(moon, moon.Parent, system.GetMoonData(moon).SiderealOrbitalPeriodSeconds, orbitsKept);
            }

            Restart(system.World.ElapsedSeconds);
            system.World.StepCompleted += OnStepCompleted;
        }

        public int Capacity { get; }

        /// <summary>All trails: the planets first, then the moons, in the order of the physics world.</summary>
        public IReadOnlyList<Trail> Trails => _trails;

        /// <summary>The trail of a planet or moon, or null for the Sun (which has no parent to measure from).</summary>
        public Trail GetTrail(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return _byBody.TryGetValue(body, out Trail trail) ? trail : null;
        }

        /// <summary>
        /// Forgets all recorded history and starts again from the bodies' CURRENT positions. Measured periods restart too.
        /// </summary>
        public void Clear()
        {
            Restart(_system.World.ElapsedSeconds);
        }

        public void Dispose()
        {
            _system.World.StepCompleted -= OnStepCompleted;
        }

        private void Add(CelestialBody body, CelestialBody parent, double referencePeriodSeconds, double orbitsKept)
        {
            double interval = referencePeriodSeconds * orbitsKept / Capacity;
            var trail = new Trail(body, parent, referencePeriodSeconds, interval, Capacity);
            _trails.Add(trail);
            _byBody.Add(body, trail);
        }

        private void Restart(double time)
        {
            _lastTime = time;
            foreach (Trail trail in _trails)
            {
                trail.Buffer.Clear();
                Vector3d offset = trail.Body.Position - trail.Parent.Position;
                Vector3d relativeVelocity = trail.Body.Velocity - trail.Parent.Velocity;

                trail.Counter = RevolutionCounter.FromState(offset, relativeVelocity);
                trail.Counter.Start(time, offset);
                trail.Buffer.Add(time, offset);
                trail.NextSampleTime = time + trail.SampleInterval;
            }
        }

        private void OnStepCompleted(double time)
        {
            if (time < _lastTime - 1e-6)
            {
                // The clock went backwards: the world was reset. The old history belongs to a different run.
                Restart(time);
                return;
            }

            _lastTime = time;
            for (int i = 0; i < _trails.Count; i++)
            {
                Trail trail = _trails[i];
                if (time < trail.NextSampleTime) continue;

                Vector3d offset = trail.Body.Position - trail.Parent.Position;
                if (offset.IsFinite)
                {
                    trail.Buffer.Add(time, offset);
                    trail.Counter.Update(time, offset);
                }

                trail.NextSampleTime += trail.SampleInterval;
                if (trail.NextSampleTime <= time) trail.NextSampleTime = time + trail.SampleInterval; // do not catch up in a burst
            }
        }
    }
}
