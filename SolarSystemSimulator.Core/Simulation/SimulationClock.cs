using System;
using System.Globalization;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>
    /// The simulation SPEED: how many simulated seconds pass per real second. It keeps rendering and physics apart: the
    /// window may draw 60 or 144 frames a second, while the physics advances by whatever simulated time the chosen speed
    /// asks for (the physics world then splits that into small, stable integration steps; see <see cref="StepPolicy"/>).
    ///
    /// The six presets are the ones in the specification: 1 second, 1 minute, 1 hour, 1 day, 1 month and 1 year of
    /// simulated time per real second. Any other speed between <see cref="MinimumSpeed"/> and <see cref="MaximumSpeed"/>
    /// can be set as a custom value. Whether the computer can actually keep up is decided elsewhere
    /// (<see cref="StepBudget"/>); this class only holds what was ASKED for.
    ///
    /// Whether the simulation is running or paused is the job of <see cref="SimulationController"/>, not of the clock.
    /// </summary>
    public sealed class SimulationClock
    {
        public const double Minute = 60.0;
        public const double Hour = 3600.0;
        public const double Day = 86400.0;

        /// <summary>One twelfth of a Julian year: 30.4375 days. The "month" of the speed presets.</summary>
        public const double Month = 365.25 * Day / 12.0;

        /// <summary>One Julian year: 365.25 days.</summary>
        public const double Year = 365.25 * Day;

        /// <summary>The preset speeds in simulated seconds per real second: 1 s, 1 min, 1 h, 1 day, 1 month, 1 year.</summary>
        public static readonly double[] SpeedLadder = { 1.0, Minute, Hour, Day, Month, Year };

        /// <summary>Short names of the presets, in the same order as <see cref="SpeedLadder"/>, for buttons.</summary>
        public static readonly string[] PresetNames = { "1s", "1min", "1h", "1d", "1mo", "1y" };

        /// <summary>Slowest speed that can be set: a tenth of a second per second.</summary>
        public const double MinimumSpeed = 0.1;

        /// <summary>Fastest speed that can be set: one year per second (the top preset).</summary>
        public const double MaximumSpeed = Year;

        /// <summary>
        /// Real time longer than this in one update (a stall, a breakpoint, a window drag) is cut to it, so the
        /// simulation never lurches ahead after a hitch.
        /// </summary>
        public const double MaxRealSecondsPerUpdate = 0.1;

        /// <summary>Index into <see cref="SpeedLadder"/> used at start-up: one day per second.</summary>
        public const int DefaultSpeedIndex = 3;

        private double _secondsPerSecond = SpeedLadder[DefaultSpeedIndex];

        /// <summary>Simulated seconds that pass per real second. Must be between <see cref="MinimumSpeed"/> and <see cref="MaximumSpeed"/>.</summary>
        public double SecondsPerSecond
        {
            get => _secondsPerSecond;
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "The speed must be a finite number.");
                if (value < MinimumSpeed || value > MaximumSpeed)
                    throw new ArgumentOutOfRangeException(
                        nameof(value), value,
                        "The speed must be between " + Describe(MinimumSpeed) + " and " + Describe(MaximumSpeed) + ".");
                _secondsPerSecond = value;
            }
        }

        /// <summary>Index of the preset that equals the current speed, or -1 when the speed is a custom value.</summary>
        public int PresetIndex
        {
            get
            {
                for (int i = 0; i < SpeedLadder.Length; i++)
                {
                    if (Math.Abs(_secondsPerSecond - SpeedLadder[i]) <= 1e-9 * SpeedLadder[i]) return i;
                }

                return -1;
            }
        }

        public bool IsCustomSpeed => PresetIndex < 0;

        public bool IsAtMaximumSpeed => _secondsPerSecond >= SpeedLadder[SpeedLadder.Length - 1] * (1.0 - 1e-9);

        public bool IsAtMinimumSpeed => _secondsPerSecond <= SpeedLadder[0] * (1.0 + 1e-9);

        /// <summary>Selects one of the presets by its index in <see cref="SpeedLadder"/>.</summary>
        public void SetPreset(int index)
        {
            if (index < 0 || index >= SpeedLadder.Length)
                throw new ArgumentOutOfRangeException(nameof(index), index, "The preset index must be between 0 and " + (SpeedLadder.Length - 1) + ".");
            _secondsPerSecond = SpeedLadder[index];
        }

        /// <summary>
        /// Moves to the next preset ABOVE the current speed (which may be a custom value, so 90 s/s goes to 1 hour/s).
        /// Does nothing at the top.
        /// </summary>
        public void Faster()
        {
            for (int i = 0; i < SpeedLadder.Length; i++)
            {
                if (SpeedLadder[i] > _secondsPerSecond * (1.0 + 1e-9))
                {
                    _secondsPerSecond = SpeedLadder[i];
                    return;
                }
            }
        }

        /// <summary>Moves to the next preset BELOW the current speed. Does nothing at the bottom.</summary>
        public void Slower()
        {
            for (int i = SpeedLadder.Length - 1; i >= 0; i--)
            {
                if (SpeedLadder[i] < _secondsPerSecond * (1.0 - 1e-9))
                {
                    _secondsPerSecond = SpeedLadder[i];
                    return;
                }
            }
        }

        /// <summary>
        /// Simulated seconds to advance for <paramref name="realSeconds"/> of real time: the real time (cut to
        /// <see cref="MaxRealSecondsPerUpdate"/>) multiplied by the speed.
        /// </summary>
        public double SimulatedSecondsFor(double realSeconds)
        {
            if (double.IsNaN(realSeconds) || double.IsInfinity(realSeconds) || realSeconds < 0.0)
                throw new ArgumentOutOfRangeException(nameof(realSeconds), realSeconds, "Real time must be finite and not negative.");

            return Math.Min(realSeconds, MaxRealSecondsPerUpdate) * _secondsPerSecond;
        }

        /// <summary>Human-readable speed, for example "1 day/s" or "1 year/s".</summary>
        public string Describe()
        {
            return Describe(_secondsPerSecond);
        }

        /// <summary>
        /// Formats a speed in simulated seconds per real second using the largest unit that gives a value of at least 1:
        /// seconds, minutes, hours, days, months (30.4375 days) or years (365.25 days). "1 hour/s", "2.5 days/s".
        /// </summary>
        public static string Describe(double secondsPerSecond)
        {
            if (double.IsNaN(secondsPerSecond) || double.IsInfinity(secondsPerSecond) || secondsPerSecond < 0.0) return "?";

            if (secondsPerSecond >= Year * (1.0 - 1e-9)) return Unit(secondsPerSecond / Year, "year");
            if (secondsPerSecond >= Month * (1.0 - 1e-9)) return Unit(secondsPerSecond / Month, "month");
            if (secondsPerSecond >= Day * (1.0 - 1e-9)) return Unit(secondsPerSecond / Day, "day");
            if (secondsPerSecond >= Hour * (1.0 - 1e-9)) return Unit(secondsPerSecond / Hour, "hour");
            if (secondsPerSecond >= Minute * (1.0 - 1e-9)) return Unit(secondsPerSecond / Minute, "minute");
            return Unit(secondsPerSecond, "second");
        }

        private static string Unit(double value, string name)
        {
            string number = value.ToString("0.##", CultureInfo.InvariantCulture);
            bool singular = Math.Abs(value - 1.0) < 1e-9;
            return number + " " + name + (singular ? "" : "s") + "/s";
        }
    }
}
