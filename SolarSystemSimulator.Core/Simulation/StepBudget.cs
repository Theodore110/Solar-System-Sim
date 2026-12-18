using System;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>
    /// Keeps the physics from starving the display. It learns how many integration steps per real second this computer
    /// delivers and turns that into a limit on the number of steps one frame may take.
    ///
    ///   limit = estimated steps per second x seconds of each frame given to physics
    ///
    /// When the requested speed needs more steps than the limit, the physics world advances less simulated time than
    /// asked (see <see cref="Physics.PhysicsWorld.Advance"/>) and the controller reports the achieved speed instead of
    /// the requested one. The step size is NOT changed to compensate, so the accuracy never depends on the machine; only
    /// the speed does.
    ///
    /// The estimate is an exponential moving average of measured throughput, so it adapts if the machine gets busy
    /// and recovers quickly afterwards. Measurements of fewer than <see cref="MinimumSample"/> steps are ignored because
    /// timing a handful of steps is mostly noise.
    /// </summary>
    public sealed class StepBudget
    {
        /// <summary>Fewest steps in one measurement for it to count.</summary>
        public const int MinimumSample = 50;

        /// <summary>The limit never falls below this many steps per frame, so the simulation always creeps forward.</summary>
        public const int MinimumLimit = 200;

        /// <summary>The limit never rises above this many steps per frame (the physics world's own ceiling).</summary>
        public const int MaximumLimit = 200000;

        private const double Smoothing = 0.3; // weight of a new measurement

        private double _stepsPerSecond;

        /// <param name="secondsPerFrame">Real seconds of each frame that physics may use. 0.010 leaves 6.7 ms of a 60 Hz frame for drawing.</param>
        /// <param name="initialStepsPerSecond">Throughput assumed before anything has been measured (deliberately modest).</param>
        public StepBudget(double secondsPerFrame = 0.010, double initialStepsPerSecond = 100000.0)
        {
            if (!(secondsPerFrame > 0.0) || double.IsInfinity(secondsPerFrame))
                throw new ArgumentOutOfRangeException(nameof(secondsPerFrame), secondsPerFrame, "The time per frame must be positive and finite.");
            if (!(initialStepsPerSecond > 0.0) || double.IsInfinity(initialStepsPerSecond))
                throw new ArgumentOutOfRangeException(nameof(initialStepsPerSecond), initialStepsPerSecond, "The initial throughput must be positive and finite.");

            SecondsPerFrame = secondsPerFrame;
            _stepsPerSecond = initialStepsPerSecond;
        }

        public double SecondsPerFrame { get; }

        /// <summary>Current estimate of integration steps per second of computing time.</summary>
        public double EstimatedStepsPerSecond => _stepsPerSecond;

        /// <summary>How many integration steps one frame may take.</summary>
        public int SubstepLimit
        {
            get
            {
                double limit = _stepsPerSecond * SecondsPerFrame;
                if (limit >= MaximumLimit) return MaximumLimit;
                if (limit <= MinimumLimit) return MinimumLimit;
                return (int)limit;
            }
        }

        /// <summary>Records that <paramref name="steps"/> integration steps took <paramref name="computeSeconds"/> of real time.</summary>
        public void Record(int steps, double computeSeconds)
        {
            if (steps < MinimumSample) return;
            if (double.IsNaN(computeSeconds) || double.IsInfinity(computeSeconds) || !(computeSeconds > 0.0)) return;

            double measured = steps / computeSeconds;
            _stepsPerSecond += Smoothing * (measured - _stepsPerSecond);
        }
    }
}
