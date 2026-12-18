using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Owns the simulated bodies, the gravity solver and the integrator, and advances simulated time.
    ///
    /// <see cref="Advance"/> never takes one large step: it splits the requested time into equal
    /// substeps no longer than <see cref="MaxTimeStep"/>. That is what keeps the simulation stable at
    /// high speed (one year per real second is simply more substeps, not bigger ones). The number
    /// of substeps per call is capped by <see cref="MaxSubstepsPerAdvance"/>; when the cap bites,
    /// Advance simulates less time than asked and reports how much, so the caller can slow down
    /// instead of freezing the application.
    ///
    /// All units are SI. Nothing here depends on rendering or display scale.
    /// </summary>
    public sealed class PhysicsWorld
    {
        public const double DefaultMaxTimeStep = 120.0; // seconds
        public const int DefaultMaxSubstepsPerAdvance = 200000;

        private readonly List<CelestialBody> _bodies = new List<CelestialBody>();
        private double _maxTimeStep = DefaultMaxTimeStep;
        private int _maxSubsteps = DefaultMaxSubstepsPerAdvance;

        public PhysicsWorld(GravitySolver solver = null, IIntegrator integrator = null)
        {
            Solver = solver ?? new GravitySolver();
            Integrator = integrator ?? new VelocityVerletIntegrator();
        }

        public GravitySolver Solver { get; }

        public IIntegrator Integrator { get; }

        public IReadOnlyList<CelestialBody> Bodies => _bodies;

        /// <summary>Simulated seconds since the last reset.</summary>
        public double ElapsedSeconds { get; private set; }

        /// <summary>
        /// Raised after every single integration step with the simulated time (seconds since the last reset) at the
        /// END of that step. Trajectory recording uses it to sample positions at exact simulated times even when one
        /// <see cref="Advance"/> call covers thousands of steps. Handlers run inside the simulation loop, so they must
        /// be quick and must not change the bodies.
        /// </summary>
        public event Action<double> StepCompleted;

        /// <summary>Longest single integration step in seconds.</summary>
        public double MaxTimeStep
        {
            get => _maxTimeStep;
            set
            {
                if (!(value > 0.0) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Maximum time step must be positive and finite.");
                _maxTimeStep = value;
            }
        }

        public int MaxSubstepsPerAdvance
        {
            get => _maxSubsteps;
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(value), value, "At least one substep is required.");
                _maxSubsteps = value;
            }
        }

        public void AddBody(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (_bodies.Contains(body)) throw new ArgumentException("Body '" + body.Name + "' is already in the world.", nameof(body));

            _bodies.Add(body);
            Integrator.Invalidate();
        }

        /// <summary>Records every body's current position and velocity as its initial conditions.</summary>
        public void SaveInitialState()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].SaveInitialState();
            }
        }

        /// <summary>Restores every body to its saved initial state and sets the clock back to zero.</summary>
        public void ResetToInitialState()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].ResetToInitialState();
            }

            ElapsedSeconds = 0.0;
            Integrator.Invalidate();
        }

        /// <summary>
        /// Advances the simulation by exactly one integration step of <paramref name="timeStep"/> seconds
        /// (the "step forward one timestep" control). The step is used as given, not split.
        /// </summary>
        public void Step(double timeStep)
        {
            Integrator.Step(_bodies, Solver, timeStep);
            ElapsedSeconds += timeStep;
            AdvanceRotations(timeStep);
            ThrowIfNonFinite();
            StepCompleted?.Invoke(ElapsedSeconds);
        }

        /// <summary>
        /// Advances simulated time by up to <paramref name="seconds"/> using equal substeps of at most
        /// <see cref="MaxTimeStep"/>. Returns the simulated time actually advanced, which is less than
        /// requested only when <see cref="MaxSubstepsPerAdvance"/> limits the work.
        /// </summary>
        public double Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Time to advance must be finite and not negative.");
            if (seconds == 0.0) return 0.0;

            double wanted = Math.Ceiling(seconds / _maxTimeStep);
            int substeps;
            double stepSize;
            if (wanted > _maxSubsteps)
            {
                substeps = _maxSubsteps;
                stepSize = _maxTimeStep;
            }
            else
            {
                substeps = (int)wanted;
                stepSize = seconds / substeps;
            }

            Action<double> observer = StepCompleted;
            double startTime = ElapsedSeconds;
            for (int i = 0; i < substeps; i++)
            {
                Integrator.Step(_bodies, Solver, stepSize);
                observer?.Invoke(startTime + (i + 1) * stepSize);
            }

            double advanced = substeps * stepSize;
            ElapsedSeconds += advanced;
            AdvanceRotations(advanced);
            ThrowIfNonFinite();
            return advanced;
        }

        private void AdvanceRotations(double seconds)
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].AdvanceRotation(seconds);
            }
        }

        private void ThrowIfNonFinite()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                CelestialBody body = _bodies[i];
                if (!body.Position.IsFinite || !body.Velocity.IsFinite)
                {
                    throw new InvalidOperationException(
                        "The simulation became numerically unstable: '" + body.Name +
                        "' has a non-finite position or velocity. Reduce MaxTimeStep or check the initial conditions.");
                }
            }
        }
    }
}
