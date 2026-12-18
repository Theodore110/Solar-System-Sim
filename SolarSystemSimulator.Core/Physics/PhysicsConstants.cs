namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Physical constants in SI units (metres, kilograms, seconds).
    /// </summary>
    public static class PhysicsConstants
    {
        /// <summary>Newtonian constant of gravitation G, in m^3 kg^-1 s^-2 (CODATA 2018).</summary>
        public const double GravitationalConstant = 6.67430e-11;

        /// <summary>One astronomical unit in metres (IAU 2012 exact definition).</summary>
        public const double AstronomicalUnit = 1.495978707e11;

        public const double SecondsPerMinute = 60.0;
        public const double SecondsPerHour = 3600.0;
        public const double SecondsPerDay = 86400.0;

        /// <summary>Julian year (365.25 days) in seconds.</summary>
        public const double SecondsPerJulianYear = 365.25 * SecondsPerDay;
    }
}
