using System;
using System.Globalization;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>The outcome of reading a custom speed typed by the user.</summary>
    public readonly struct SpeedParseResult
    {
        private SpeedParseResult(bool success, double secondsPerSecond, string error)
        {
            Success = success;
            SecondsPerSecond = secondsPerSecond;
            Error = error;
        }

        public bool Success { get; }

        /// <summary>The speed in simulated seconds per real second (0 when parsing failed).</summary>
        public double SecondsPerSecond { get; }

        /// <summary>Why the text was rejected (empty when it was accepted). Short enough for one line of the screen.</summary>
        public string Error { get; }

        public static SpeedParseResult Ok(double secondsPerSecond)
        {
            return new SpeedParseResult(true, secondsPerSecond, string.Empty);
        }

        public static SpeedParseResult Fail(string error)
        {
            return new SpeedParseResult(false, 0.0, error);
        }
    }

    /// <summary>
    /// Reads a speed such as "2 days", "36h", "1.5 months", "90 s" or "0.5y" (optionally followed by "/s" or "per second").
    /// A number with no unit means DAYS per second. The result is checked against the clock's allowed range.
    ///
    /// Units: s, sec, second(s); min, minute(s); h, hr, hour(s); d, day(s); w, week(s); mo, month(s); y, yr, year(s).
    /// A bare "m" is refused because it could mean minute or month.
    /// </summary>
    public static class SpeedParser
    {
        public static SpeedParseResult Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return SpeedParseResult.Fail("Type a speed, e.g. 3 days");

            string cleaned = text.Trim().ToLowerInvariant();
            foreach (string suffix in new[] { "per second", "/sec", "/s" })
            {
                if (cleaned.EndsWith(suffix, StringComparison.Ordinal))
                {
                    cleaned = cleaned.Substring(0, cleaned.Length - suffix.Length).TrimEnd();
                    break;
                }
            }

            // Split into a leading number and a unit.
            int split = 0;
            while (split < cleaned.Length && (char.IsDigit(cleaned[split]) || cleaned[split] == '.' || cleaned[split] == '-' || cleaned[split] == '+')) split++;

            // "1e3"-style exponents are not supported: they would clash with units; keep the rule simple.
            string numberText = cleaned.Substring(0, split);
            string unitText = cleaned.Substring(split).Trim();

            if (numberText.Length == 0) return SpeedParseResult.Fail("Start with a number, e.g. 3 days");
            if (!double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                double.IsNaN(value) || double.IsInfinity(value))
                return SpeedParseResult.Fail("'" + numberText + "' is not a number");
            if (!(value > 0.0)) return SpeedParseResult.Fail("The speed must be above zero");

            double unitSeconds;
            switch (unitText)
            {
                case "": unitSeconds = SimulationClock.Day; break;
                case "s": case "sec": case "secs": case "second": case "seconds": unitSeconds = 1.0; break;
                case "min": case "mins": case "minute": case "minutes": unitSeconds = SimulationClock.Minute; break;
                case "h": case "hr": case "hrs": case "hour": case "hours": unitSeconds = SimulationClock.Hour; break;
                case "d": case "day": case "days": unitSeconds = SimulationClock.Day; break;
                case "w": case "wk": case "week": case "weeks": unitSeconds = 7.0 * SimulationClock.Day; break;
                case "mo": case "mos": case "month": case "months": unitSeconds = SimulationClock.Month; break;
                case "y": case "yr": case "yrs": case "year": case "years": unitSeconds = SimulationClock.Year; break;
                case "m": return SpeedParseResult.Fail("'m' is unclear: write min or mo");
                default: return SpeedParseResult.Fail("Unknown unit '" + unitText + "' (use s, min, h, d, mo, y)");
            }

            double speed = value * unitSeconds;
            if (double.IsInfinity(speed)) return SpeedParseResult.Fail("That speed is too large");
            if (speed < SimulationClock.MinimumSpeed * (1.0 - 1e-12))
                return SpeedParseResult.Fail("Slowest speed is " + SimulationClock.Describe(SimulationClock.MinimumSpeed));
            if (speed > SimulationClock.MaximumSpeed * (1.0 + 1e-12))
                return SpeedParseResult.Fail("Fastest speed is " + SimulationClock.Describe(SimulationClock.MaximumSpeed));

            return SpeedParseResult.Ok(Math.Min(SimulationClock.MaximumSpeed, Math.Max(SimulationClock.MinimumSpeed, speed)));
        }
    }
}
