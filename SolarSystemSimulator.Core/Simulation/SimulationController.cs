using System;
using System.Diagnostics;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>Whether simulated time is advancing.</summary>
    public enum RunState
    {
        /// <summary>At the initial conditions, time zero, waiting for Start. (Also the state after Reset.)</summary>
        NotStarted,

        /// <summary>Simulated time advances with real time at the chosen speed.</summary>
        Running,

        /// <summary>Stopped part-way; Resume continues exactly from here.</summary>
        Paused
    }

    /// <summary>
    /// The simulation controls as one testable object: Start, Pause, Resume, step once, Reset, Restart and the speed.
    /// It sits between the user interface and the physics world and holds every rule about when time may move.
    ///
    ///   Start    NotStarted -> Running.
    ///   Pause    Running -> Paused.
    ///   Resume   Paused -> Running.
    ///   Step     advances exactly one integration step and leaves the simulation Paused (a running simulation is paused first).
    ///   Reset    puts every body back at its initial conditions, time zero, and waits (NotStarted).
    ///
    /// After a numerical failure (<see cref="ErrorMessage"/>) the simulation stays Paused and Start, Resume and Step do
    /// nothing until Reset or Restart clears the failure.
    ///   Restart  Reset followed immediately by Start.
    ///
    /// Reset and Restart restore the stored initial conditions, so the replayed motion is the same as the first time as
    /// long as the same speed (the same step size, see <see cref="StepPolicy"/>) is used. The speed setting is not
    /// changed by either of them.
    ///
    /// <see cref="Update"/> is called once per frame with the real time that passed. It advances the physics only while
    /// Running, chooses the integration step from the speed, limits the work per frame with the <see cref="StepBudget"/>,
    /// and turns a numerical failure into <see cref="ErrorMessage"/> plus Paused instead of letting it escape.
    /// </summary>
    public sealed class SimulationController : IDisposable
    {
        /// <summary>Fraction of the factory's longest accepted step that the fast speeds may use (a safety margin).</summary>
        public const double StepCeilingFraction = 0.9;

        private readonly SolarSystem _system;
        private readonly Func<double> _wallClockSeconds;
        private int _stepsThisUpdate;
        private double _speedRatio = 1.0;

        /// <param name="system">The system to control. Its bodies must already have their initial state saved (the factory does this).</param>
        /// <param name="clock">The speed holder; a new one at the default speed if null.</param>
        /// <param name="budget">The per-frame step limit; a new default one if null.</param>
        /// <param name="wallClockSeconds">Source of real time in seconds for timing the physics; the system stopwatch if null. Tests pass a fake.</param>
        public SimulationController(
            SolarSystem system, SimulationClock clock = null, StepBudget budget = null, Func<double> wallClockSeconds = null)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
            Clock = clock ?? new SimulationClock();
            Budget = budget ?? new StepBudget();
            _wallClockSeconds = wallClockSeconds ?? DefaultWallClock;

            double baseStep = system.World.MaxTimeStep;
            double ceiling = baseStep;
            if (system.Moons.Count > 0)
            {
                ceiling = Math.Max(baseStep, StepCeilingFraction * SolarSystemFactory.LongestAcceptedTimeStep(true));
            }

            StepPolicy = new StepPolicy(baseStep, ceiling);
            system.World.StepCompleted += CountStep;
            State = RunState.NotStarted;
        }

        public SolarSystem System => _system;

        public SimulationClock Clock { get; }

        public StepBudget Budget { get; }

        public StepPolicy StepPolicy { get; }

        public RunState State { get; private set; }

        public bool IsRunning => State == RunState.Running;

        /// <summary>Text of the last numerical failure, or null. Cleared by Reset and Restart. A failure also pauses the simulation.</summary>
        public string ErrorMessage { get; private set; }

        /// <summary>Raised after Reset or Restart has put the bodies back, so that histories (trails) can be cleared.</summary>
        public event Action StateRestored;

        /// <summary>Simulated seconds that pass per real second, as requested.</summary>
        public double RequestedSpeed => Clock.SecondsPerSecond;

        /// <summary>
        /// Fraction of the requested speed actually being simulated, smoothed over about half a second: 1 when the computer keeps up,
        /// less when the per-frame step limit holds the simulation back. 1 while not running.
        /// </summary>
        public double SpeedRatio => State == RunState.Running ? _speedRatio : 1.0;

        /// <summary>Speed actually achieved, in simulated seconds per real second.</summary>
        public double AchievedSpeed => RequestedSpeed * SpeedRatio;

        /// <summary>True while running and the computer cannot keep up with the requested speed.</summary>
        public bool IsSpeedLimited => State == RunState.Running && _speedRatio < 0.9;

        /// <summary>Longest integration step (seconds) used at the current speed.</summary>
        public double CurrentStepSeconds => StepPolicy.StepFor(Clock.SecondsPerSecond);

        /// <summary>Simulated seconds since time zero.</summary>
        public double ElapsedSeconds => _system.World.ElapsedSeconds;

        /// <summary>True when time may be advanced: false after a numerical failure, until Reset or Restart clears it.</summary>
        public bool CanAdvance => ErrorMessage == null;

        public void Start()
        {
            if (State == RunState.NotStarted && CanAdvance) State = RunState.Running;
        }

        public void Pause()
        {
            if (State == RunState.Running) State = RunState.Paused;
        }

        public void Resume()
        {
            if (State == RunState.Paused && CanAdvance) State = RunState.Running;
        }

        /// <summary>Space bar: Start from the beginning, Pause while running, Resume while paused.</summary>
        public void TogglePause()
        {
            switch (State)
            {
                case RunState.NotStarted: Start(); break;
                case RunState.Running: Pause(); break;
                default: Resume(); break;
            }
        }

        /// <summary>
        /// Advances exactly one integration step of <see cref="CurrentStepSeconds"/> and leaves the simulation Paused.
        /// Returns the simulated seconds advanced (0 if the step failed).
        /// </summary>
        public double StepOnce()
        {
            if (!CanAdvance) return 0.0;
            if (State == RunState.Running) State = RunState.Paused;
            double step = CurrentStepSeconds;
            try
            {
                _system.World.Step(step);
            }
            catch (InvalidOperationException ex)
            {
                Fail(ex);
                return 0.0;
            }

            if (State == RunState.NotStarted) State = RunState.Paused;
            return step;
        }

        /// <summary>Restores the initial conditions and waits for Start (time zero).</summary>
        public void Reset()
        {
            _system.World.ResetToInitialState();
            ErrorMessage = null;
            _speedRatio = 1.0;
            State = RunState.NotStarted;
            StateRestored?.Invoke();
        }

        /// <summary>Restores the initial conditions and starts running at once.</summary>
        public void Restart()
        {
            Reset();
            State = RunState.Running;
        }

        /// <summary>
        /// Called once per frame. Advances the physics only while Running. Returns the simulated seconds advanced.
        /// </summary>
        public double Update(double realSeconds)
        {
            if (double.IsNaN(realSeconds) || double.IsInfinity(realSeconds) || realSeconds < 0.0)
                throw new ArgumentOutOfRangeException(nameof(realSeconds), realSeconds, "Real time must be finite and not negative.");
            if (State != RunState.Running) return 0.0;

            double requested = Clock.SimulatedSecondsFor(realSeconds);
            if (!(requested > 0.0)) return 0.0;

            PhysicsWorld world = _system.World;
            world.MaxTimeStep = CurrentStepSeconds;
            world.MaxSubstepsPerAdvance = Budget.SubstepLimit;

            _stepsThisUpdate = 0;
            double started = _wallClockSeconds();
            double advanced;
            try
            {
                advanced = world.Advance(requested);
            }
            catch (InvalidOperationException ex)
            {
                Fail(ex);
                return 0.0;
            }

            double finished = _wallClockSeconds();
            Budget.Record(_stepsThisUpdate, finished - started);

            double ratio = advanced / requested;
            double weight = 1.0 - Math.Exp(-Math.Min(realSeconds, SimulationClock.MaxRealSecondsPerUpdate) / 0.5);
            _speedRatio += weight * (ratio - _speedRatio);
            return advanced;
        }

        /// <summary>Stops listening to the physics world. Call when the controller is no longer used (the game does so when it closes).</summary>
        public void Dispose()
        {
            _system.World.StepCompleted -= CountStep;
        }

        private void Fail(InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
            State = RunState.Paused;
        }

        private void CountStep(double elapsed)
        {
            _stepsThisUpdate++;
        }

        private static double DefaultWallClock()
        {
            return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        }
    }
}
