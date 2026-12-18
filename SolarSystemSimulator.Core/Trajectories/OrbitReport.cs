using System;
using System.Collections.Generic;
using System.Globalization;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Trajectories
{
    /// <summary>
    /// The numbers shown for one orbit, with the values that come from the simulation kept apart from the one that
    /// comes from measurement of the real solar system:
    ///  * PREDICTED period and eccentricity: the osculating (instantaneous) Kepler orbit of the current simulated state.
    ///    They drift as the other bodies perturb the orbit; for the Moon the period varies by a few percent in a month.
    ///  * MEASURED period: the time the simulated body actually took to go round, from the revolution counter. It
    ///    is NaN until one full revolution has been completed since the history was last cleared.
    ///  * REFERENCE period: the published sidereal period.
    /// </summary>
    public readonly struct OrbitReport
    {
        private OrbitReport(
            string name, string parentName, bool isBound, double eccentricity, double semiMajorAxis, double periapsis, double apoapsis,
            double predictedPeriod, double referencePeriod, double measuredPeriod, int revolutions)
        {
            Name = name;
            ParentName = parentName;
            IsBound = isBound;
            Eccentricity = eccentricity;
            SemiMajorAxisMetres = semiMajorAxis;
            PeriapsisMetres = periapsis;
            ApoapsisMetres = apoapsis;
            PredictedPeriodSeconds = predictedPeriod;
            ReferencePeriodSeconds = referencePeriod;
            MeasuredPeriodSeconds = measuredPeriod;
            Revolutions = revolutions;
        }

        public string Name { get; }
        public string ParentName { get; }
        public bool IsBound { get; }
        public double Eccentricity { get; }
        public double SemiMajorAxisMetres { get; }
        public double PeriapsisMetres { get; }
        public double ApoapsisMetres { get; }
        public double PredictedPeriodSeconds { get; }
        public double ReferencePeriodSeconds { get; }
        public double MeasuredPeriodSeconds { get; }
        public int Revolutions { get; }

        /// <summary>(predicted - reference) / reference, or NaN if the orbit is not bound.</summary>
        public double PredictedPeriodError => (PredictedPeriodSeconds - ReferencePeriodSeconds) / ReferencePeriodSeconds;

        /// <summary>(measured - reference) / reference, or NaN until a revolution has been measured.</summary>
        public double MeasuredPeriodError => (MeasuredPeriodSeconds - ReferencePeriodSeconds) / ReferencePeriodSeconds;

        public static OrbitReport Create(Trail trail)
        {
            if (trail == null) throw new ArgumentNullException(nameof(trail));

            OrbitalElements elements = OrbitalMechanics.ComputeElements(trail.Body, trail.Parent);
            bool bound = elements.IsBound;
            return new OrbitReport(
                trail.Body.Name, trail.Parent.Name, bound,
                elements.Eccentricity,
                elements.SemiMajorAxis,
                elements.Periapsis,
                bound ? elements.Apoapsis : double.NaN,
                bound ? elements.Period : double.NaN,
                trail.ReferencePeriodSeconds,
                trail.Counter.MeasuredPeriod,
                trail.Counter.Revolutions);
        }

        /// <summary>Text lines for the orbit read-out (plain ASCII, so the built-in bitmap font can draw them).</summary>
        public IReadOnlyList<string> ToLines()
        {
            var lines = new List<string>();
            lines.Add("ORBIT OF " + Name.ToUpperInvariant() + " AROUND " + ParentName.ToUpperInvariant() + " (osculating, from simulated state)");
            if (!IsBound)
            {
                lines.Add("not bound to " + ParentName + " at this moment");
                return lines;
            }

            lines.Add("eccentricity " + Eccentricity.ToString("0.0000", CultureInfo.InvariantCulture) +
                      "   closest " + FormatDistance(PeriapsisMetres) + "   farthest " + FormatDistance(ApoapsisMetres));
            lines.Add("period: predicted " + FormatPeriod(PredictedPeriodSeconds) + " (" + FormatPercent(PredictedPeriodError) + ")   published " +
                      FormatPeriod(ReferencePeriodSeconds));
            lines.Add(double.IsNaN(MeasuredPeriodSeconds)
                ? "period: measured -- (needs one full revolution of simulated time)"
                : "period: measured " + FormatPeriod(MeasuredPeriodSeconds) + " (" + FormatPercent(MeasuredPeriodError) + ")   over " +
                  Revolutions.ToString(CultureInfo.InvariantCulture) + (Revolutions == 1 ? " revolution" : " revolutions"));
            return lines;
        }

        /// <summary>Formats a period as hours below two days, days below two years, otherwise years.</summary>
        public static string FormatPeriod(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return "--";
            if (seconds < 2.0 * 86400.0) return (seconds / 3600.0).ToString("0.00", CultureInfo.InvariantCulture) + " h";
            if (seconds < 2.0 * 365.25 * 86400.0) return (seconds / 86400.0).ToString("0.00", CultureInfo.InvariantCulture) + " d";
            return (seconds / (365.25 * 86400.0)).ToString("0.000", CultureInfo.InvariantCulture) + " y";
        }

        /// <summary>Formats a distance in km below one million km, otherwise in AU.</summary>
        public static string FormatDistance(double metres)
        {
            if (double.IsNaN(metres) || double.IsInfinity(metres)) return "--";
            double km = metres / 1000.0;
            if (km < 1e6) return km.ToString("#,##0", CultureInfo.InvariantCulture) + " km";
            return (metres / PhysicsConstants.AstronomicalUnit).ToString("0.000", CultureInfo.InvariantCulture) + " AU";
        }

        private static string FormatPercent(double fraction)
        {
            if (double.IsNaN(fraction)) return "--";
            return (fraction >= 0.0 ? "+" : "") + (fraction * 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "%";
        }
    }
}
