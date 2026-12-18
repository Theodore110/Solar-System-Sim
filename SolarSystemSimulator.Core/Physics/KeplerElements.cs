namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Classical Kepler elements describing an orbit at one instant, in SI units and radians, with
    /// angles measured in the standard ecliptic frame (see <see cref="EclipticFrame"/>).
    /// Used only to create INITIAL CONDITIONS; afterwards the body moves under gravity alone.
    /// </summary>
    public readonly struct KeplerElements
    {
        public KeplerElements(
            double semiMajorAxis, double eccentricity, double inclination,
            double longitudeOfAscendingNode, double argumentOfPeriapsis, double meanAnomaly)
        {
            SemiMajorAxis = semiMajorAxis;
            Eccentricity = eccentricity;
            Inclination = inclination;
            LongitudeOfAscendingNode = longitudeOfAscendingNode;
            ArgumentOfPeriapsis = argumentOfPeriapsis;
            MeanAnomaly = meanAnomaly;
        }

        /// <summary>Semi-major axis a, in metres.</summary>
        public readonly double SemiMajorAxis;

        /// <summary>Eccentricity e, in [0, 1).</summary>
        public readonly double Eccentricity;

        /// <summary>Inclination i of the orbit plane to the ecliptic, in radians.</summary>
        public readonly double Inclination;

        /// <summary>Longitude of the ascending node (capital omega), in radians.</summary>
        public readonly double LongitudeOfAscendingNode;

        /// <summary>Argument of periapsis (small omega): angle from the ascending node to periapsis along the orbit, in radians.</summary>
        public readonly double ArgumentOfPeriapsis;

        /// <summary>Mean anomaly M: the fraction of the orbital period since periapsis, expressed as an angle (0 at periapsis, pi at apoapsis).</summary>
        public readonly double MeanAnomaly;
    }
}
