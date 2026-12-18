using System;
using System.Globalization;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;

namespace SolarSystemSimulator.Information
{
    /// <summary>Number formatting for the information panel. Plain ASCII, compact (the panel is narrow), culture-independent.</summary>
    public static class InfoFormat
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Scientific notation with four significant digits: "5.972e+24 kg".</summary>
        public static string Scientific(double value, string unit)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "--";
            return value.ToString("0.000e+00", Invariant) + " " + unit;
        }

        public static string Mass(double kilograms)
        {
            return Scientific(kilograms, "kg");
        }

        public static string Radius(double metres)
        {
            if (double.IsNaN(metres) || double.IsInfinity(metres)) return "--";
            double km = metres / 1000.0;
            return (km < 100.0 ? km.ToString("0.0", Invariant) : km.ToString("#,##0", Invariant)) + " km";
        }

        /// <summary>Below a million kilometres: kilometres. Otherwise AU first, then millions of km: "1.000 AU (149.6 M km)".</summary>
        public static string Distance(double metres)
        {
            if (double.IsNaN(metres) || double.IsInfinity(metres)) return "--";
            double km = metres / 1000.0;
            if (km < 1.0e6) return km.ToString("#,##0", Invariant) + " km";

            double au = metres / PhysicsConstants.AstronomicalUnit;
            double millionKm = km / 1.0e6;
            string auText = au < 10.0 ? au.ToString("0.000", Invariant) : au.ToString("0.00", Invariant);
            string mkmText = millionKm < 1000.0 ? millionKm.ToString("0.0", Invariant) : millionKm.ToString("0", Invariant);
            return auText + " AU (" + mkmText + " M km)";
        }

        /// <summary>Metres per second below 1 km/s, otherwise kilometres per second.</summary>
        public static string Speed(double metresPerSecond)
        {
            if (double.IsNaN(metresPerSecond) || double.IsInfinity(metresPerSecond)) return "--";
            if (metresPerSecond < 1000.0) return metresPerSecond.ToString("0.0", Invariant) + " m/s";
            return (metresPerSecond / 1000.0).ToString("0.00", Invariant) + " km/s";
        }

        public static string Acceleration(double metresPerSecondSquared)
        {
            return Scientific(metresPerSecondSquared, "m/s^2");
        }

        public static string Force(double newtons)
        {
            return Scientific(newtons, "N");
        }

        /// <summary>Hours under two days, days under two years, otherwise years (same rule as the orbit read-out).</summary>
        public static string Period(double seconds)
        {
            return OrbitReport.FormatPeriod(seconds);
        }

        public static string Eccentricity(double e)
        {
            if (double.IsNaN(e) || double.IsInfinity(e)) return "--";
            return e.ToString("0.0000", Invariant);
        }

        public static string Degrees(double radians)
        {
            return (radians * 180.0 / Math.PI).ToString("0.0", Invariant) + " deg";
        }
    }
}
