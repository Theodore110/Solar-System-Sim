using System;
using System.Globalization;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>Text for the simulated date and the elapsed simulation time.</summary>
    public static class TimeFormat
    {
        /// <summary>
        /// Elapsed simulated time as "2 y 14 d 03:05:09" (Julian years of 365.25 days, then days, then hours:minutes:seconds),
        /// or "14 d 03:05:09" when under a year. Negative, NaN and infinite values are shown as "0 d 00:00:00" / "?".
        /// </summary>
        public static string Elapsed(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return "?";
            if (seconds < 0.0) seconds = 0.0;

            double whole = Math.Floor(seconds);
            double years = Math.Floor(whole / SimulationClock.Year);
            double rest = whole - years * SimulationClock.Year;
            double days = Math.Floor(rest / SimulationClock.Day);
            rest -= days * SimulationClock.Day;
            double hours = Math.Floor(rest / SimulationClock.Hour);
            rest -= hours * SimulationClock.Hour;
            double minutes = Math.Floor(rest / SimulationClock.Minute);
            double secs = rest - minutes * SimulationClock.Minute;

            string clock = hours.ToString("00", CultureInfo.InvariantCulture) + ":" +
                           minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                           secs.ToString("00", CultureInfo.InvariantCulture);
            string dayPart = days.ToString("0", CultureInfo.InvariantCulture) + " d " + clock;
            if (years < 1.0) return dayPart;
            return years.ToString("0", CultureInfo.InvariantCulture) + " y " + dayPart;
        }

        /// <summary>
        /// The simulated calendar date and time, "2000-01-01 12:00:00 UTC", for <paramref name="elapsedSeconds"/> after
        /// <paramref name="epoch"/>. .NET dates end in the year 9999, so beyond that the text says so instead of failing.
        /// The date is a plain count of 86,400-second days from the epoch (leap seconds and the difference between
        /// dynamical and civil time are ignored).
        /// </summary>
        public static string Date(DateTime epoch, double elapsedSeconds)
        {
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) return "?";

            try
            {
                DateTime date = epoch.AddSeconds(elapsedSeconds);
                return date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";
            }
            catch (ArgumentOutOfRangeException)
            {
                return "beyond year 9999";
            }
        }
    }
}
