using System;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>
    /// Chooses the longest integration step the physics may use for a requested simulation speed.
    ///
    /// Why it exists. The physics is only as accurate as its time step is short compared with the fastest orbit (Phobos,
    /// 7.65 hours). The factory's recommended step, about 55 s, resolves that orbit with 500 steps. At one year per real
    /// second that step would need about 570,000 steps every real second, more than an ordinary processor delivers. The
    /// factory itself accepts any step down to 100 steps per orbit (about 275 s), so for fast speeds this policy
    /// lengthens the step smoothly toward a ceiling inside that accepted range, and keeps the fine 55 s step for slow
    /// speeds where it is affordable.
    ///
    /// The rule is deterministic and depends only on the requested speed (never on how fast the computer happens to be),
    /// so the same speed always gives the same simulation:
    ///
    ///     speed &lt;= SlowSpeed (1 day/s):    step = base step
    ///     speed &gt;= FastSpeed (1 year/s):   step = maximum step
    ///     in between:                      step grows geometrically, ln(step) linear in ln(speed)
    ///
    /// The step never leaves the range [base, maximum], and never decreases when the speed increases.
    /// </summary>
    public sealed class StepPolicy
    {
        private readonly double _logSlow;
        private readonly double _logFast;
        private readonly double _logBase;
        private readonly double _logMax;

        /// <param name="baseStep">Step in seconds used at and below <paramref name="slowSpeed"/> (the finest step).</param>
        /// <param name="maximumStep">Step in seconds used at and above <paramref name="fastSpeed"/>. Must be at least the base step.</param>
        /// <param name="slowSpeed">Speed in simulated seconds per second up to which the base step is used.</param>
        /// <param name="fastSpeed">Speed at which the maximum step is reached.</param>
        public StepPolicy(
            double baseStep, double maximumStep,
            double slowSpeed = SimulationClock.Day, double fastSpeed = SimulationClock.Year)
        {
            if (!(baseStep > 0.0) || double.IsInfinity(baseStep))
                throw new ArgumentOutOfRangeException(nameof(baseStep), baseStep, "The base step must be positive and finite.");
            if (!(maximumStep >= baseStep) || double.IsInfinity(maximumStep))
                throw new ArgumentOutOfRangeException(nameof(maximumStep), maximumStep, "The maximum step must be finite and not smaller than the base step.");
            if (!(slowSpeed > 0.0) || !(fastSpeed > slowSpeed) || double.IsInfinity(fastSpeed))
                throw new ArgumentOutOfRangeException(nameof(fastSpeed), fastSpeed, "The fast speed must be finite and greater than the slow speed, which must be positive.");

            BaseStep = baseStep;
            MaximumStep = maximumStep;
            SlowSpeed = slowSpeed;
            FastSpeed = fastSpeed;
            _logSlow = Math.Log(slowSpeed);
            _logFast = Math.Log(fastSpeed);
            _logBase = Math.Log(baseStep);
            _logMax = Math.Log(maximumStep);
        }

        public double BaseStep { get; }

        public double MaximumStep { get; }

        public double SlowSpeed { get; }

        public double FastSpeed { get; }

        /// <summary>The longest integration step (seconds) to use at <paramref name="secondsPerSecond"/> simulated seconds per real second.</summary>
        public double StepFor(double secondsPerSecond)
        {
            if (double.IsNaN(secondsPerSecond) || double.IsInfinity(secondsPerSecond) || !(secondsPerSecond > 0.0))
                throw new ArgumentOutOfRangeException(nameof(secondsPerSecond), secondsPerSecond, "The speed must be positive and finite.");

            if (secondsPerSecond <= SlowSpeed) return BaseStep;
            if (secondsPerSecond >= FastSpeed) return MaximumStep;

            double t = (Math.Log(secondsPerSecond) - _logSlow) / (_logFast - _logSlow);
            double step = Math.Exp(_logBase + t * (_logMax - _logBase));
            return Math.Min(MaximumStep, Math.Max(BaseStep, step));
        }
    }
}
